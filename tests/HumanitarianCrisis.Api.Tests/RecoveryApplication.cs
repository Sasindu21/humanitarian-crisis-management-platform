using System.Net.Http.Json;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Channels;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HumanitarianCrisis.Api.Tests;

// Each test boots the real request pipeline and Identity against a fresh SQLite
// database. Credentials are synthetic, SMTP is replaced, and the Testing
// environment prevents reading the developer's User Secrets.
internal sealed class RecoveryApplication : WebApplicationFactory<Program>
{
    // A temporary SQLite file with one connection per DbContext: SQLite's own locking serialises truly
    // concurrent requests (as SQL Server does). A single shared in-memory connection is not thread-safe.
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"humanaid-tests-{Guid.NewGuid():N}.db");
    private string ConnectionString => $"Data Source={_databasePath};Pooling=False;Default Timeout=30";
    private readonly Dictionary<string, string?> _previousEnvironment = new();
    private readonly TimeSpan? _tokenLifetime;
    private readonly bool _syntheticClientIps;

    internal CapturingEmailSender Mail { get; } = new();
    internal const string ExistingEmail = "person@example.invalid";
    internal const string OriginalPassword = "BeforeRecovery7!";
    internal const string NewPassword = "AfterRecovery8!";
    internal const string FrontendOrigin = "https://humanaid.test";

    private readonly Action<IServiceCollection>? _configureServices;

    internal RecoveryApplication(TimeSpan? tokenLifetime = null, string frontendOrigin = FrontendOrigin,
        bool syntheticClientIps = false, IReadOnlyDictionary<string, string>? extraSettings = null,
        Action<IServiceCollection>? configureServices = null)
    {
        _tokenLifetime = tokenLifetime;
        _syntheticClientIps = syntheticClientIps;
        _configureServices = configureServices;
        // Minimal hosting reads these settings before Build(), so supply them
        // before the entry point runs. They exist only in this test process.
        var settings = new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["DOTNET_ENVIRONMENT"] = "Testing",
            ["Jwt__Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)),
            ["Jwt__Issuer"] = "HUMANAID-Isolated-Tests",
            ["Jwt__Audience"] = "HUMANAID-Isolated-Tests",
            ["ConnectionStrings__DefaultConnection"] = "Server=unused;Database=unused;Integrated Security=True",
            ["Operations__MigrateOnStartup"] = "false",
            ["Operations__GrantAdminEmail"] = "",
            ["PasswordReset__FrontendOrigin"] = frontendOrigin,
            ["Cors__AllowedOrigins__0"] = FrontendOrigin,
            ["Push__Subject"] = "",
            ["Push__PublicKey"] = "",
            ["Push__PrivateKey"] = "",
        };
        foreach (var (name, value) in extraSettings ?? new Dictionary<string, string>())
            settings[name] = value;
        foreach (var (name, value) in settings)
        {
            _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
        using var database = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(ConnectionString).Options);
        database.Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseContentRoot(FindBackendDirectory());
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(ConnectionString));
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Mail);
            services.RemoveAll<IDataProtectionProvider>();
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            if (_syntheticClientIps)
                services.AddSingleton<IStartupFilter, SyntheticClientIpStartupFilter>();
            if (_tokenLifetime is { } lifetime)
                services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = lifetime);
            _configureServices?.Invoke(services);
        });
    }

    internal HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    internal async Task RegisterAsync(HttpClient client, string email = ExistingEmail)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Recovery test user",
            email,
            password = OriginalPassword,
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
    }

    private static string FindBackendDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var backend = Path.Combine(directory.FullName, "backend");
            if (File.Exists(Path.Combine(backend, "HumanitarianCrisis.Api.csproj"))) return backend;
        }
        throw new DirectoryNotFoundException("Cannot locate the backend project for isolated integration tests.");
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            base.Dispose(disposing);
            if (disposing)
            {
                SqliteConnection.ClearAllPools();
                foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
                    try { File.Delete(_databasePath + suffix); } catch (IOException) { }
            }
        }
        finally
        {
            foreach (var (name, value) in _previousEnvironment)
                Environment.SetEnvironmentVariable(name, value);
        }
    }

    // Explicit isolated rate-limit tests enable this hook; the application itself
    // never trusts caller-supplied test or forwarding headers.
    private sealed class SyntheticClientIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, continuation) =>
            {
                if (IPAddress.TryParse(context.Request.Headers["X-Test-Client-IP"].ToString(), out var address))
                    context.Connection.RemoteIpAddress = address;
                await continuation();
            });
            next(app);
        };
    }
}

internal sealed record CapturedEmail(string Recipient, string Subject, string Body);

internal sealed class CapturingEmailSender : IEmailSender
{
    private readonly Channel<CapturedEmail> _attempts = Channel.CreateUnbounded<CapturedEmail>();
    private int _attemptCount;
    internal bool ThrowOnSend { get; set; }
    internal int AttemptCount => Volatile.Read(ref _attemptCount);

    public Task SendEmailAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _attemptCount);
        _attempts.Writer.TryWrite(new CapturedEmail(recipient, subject, body));
        return ThrowOnSend ? Task.FromException(new InvalidOperationException("Synthetic SMTP failure.")) : Task.CompletedTask;
    }

    internal async Task<CapturedEmail> NextAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return await _attempts.Reader.ReadAsync(timeout.Token);
    }

    internal async Task<bool> HasAttemptAsync(TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        try { return await _attempts.Reader.WaitToReadAsync(cancellation.Token); }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return false; }
    }
}
