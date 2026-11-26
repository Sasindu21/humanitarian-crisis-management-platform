using System.Net;
using System.Net.Http.Json;
using HumanitarianCrisis.Api.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class ProductionReadinessTests
{
    private static IConfiguration Settings(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static Dictionary<string, string?> Safe() => new()
    {
        ["AllowedHosts"] = "humanaid.example.org",
        ["PasswordReset:FrontendOrigin"] = "https://humanaid.example.org",
        ["DataProtection:KeysPath"] = "/var/lib/humanaid/keys",
        ["ConnectionStrings:DefaultConnection"] = "Server=db.internal;Database=HUMANAID;User ID=humanaid_app;Password=x;Encrypt=True",
    };

    [Fact]
    public void Routine_ef_command_logging_is_suppressed_so_the_outbox_poll_cannot_flood_logs()
    {
        // The category name uses dots; an underscore variant silently leaves Information enabled.
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var loggers = app.Services.GetRequiredService<ILoggerFactory>();
        var command = loggers.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command");
        Assert.False(command.IsEnabled(LogLevel.Information));
        Assert.True(command.IsEnabled(LogLevel.Warning));
        Assert.True(loggers.CreateLogger("AdministrativeAudit").IsEnabled(LogLevel.Information));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_without_revealing_it()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = RecoveryApplication.ExistingEmail, password = "Wrong-password-1!" });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }
        // Even the correct password is refused while locked, with the same generic message.
        using var correct = await client.PostAsJsonAsync("/api/auth/login", new { email = RecoveryApplication.ExistingEmail, password = RecoveryApplication.OriginalPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        Assert.Contains("Invalid email or password.", await correct.Content.ReadAsStringAsync());
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<HumanitarianCrisis.Api.Models.ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
        Assert.True(await users.IsLockedOutAsync(user!));
        Assert.InRange((await users.GetLockoutEndDateAsync(user!))!.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public void A_complete_production_configuration_passes() => Assert.Empty(ProductionReadiness.Check(Settings(Safe())));

    [Theory]
    [InlineData("AllowedHosts", "*", "AllowedHosts")]
    [InlineData("AllowedHosts", "humanaid.example.org;*", "AllowedHosts")]
    [InlineData("PasswordReset:FrontendOrigin", "", "PasswordReset:FrontendOrigin")]
    [InlineData("DataProtection:KeysPath", "", "DataProtection:KeysPath")]
    [InlineData("Operations:GrantAdminEmail", "admin@example.org", "GrantAdminEmail")]
    [InlineData("ConnectionStrings:DefaultConnection", "Server=db;Database=H;Encrypt=False", "Encrypt=True")]
    [InlineData("ConnectionStrings:DefaultConnection", "Server=db;Database=H;Encrypt=True;TrustServerCertificate=True", "TrustServerCertificate")]
    [InlineData("ConnectionStrings:DefaultConnection", "this is not = a ; valid string", "not a valid")]
    public void Unsafe_settings_are_reported(string key, string value, string expected)
    {
        var values = Safe();
        values[key] = value;
        Assert.Contains(ProductionReadiness.Check(Settings(values)), problem => problem.Contains(expected));
    }

    [Fact]
    public void The_repository_defaults_are_refused_in_production()
    {
        // appsettings.json is tuned for a developer machine (AllowedHosts "*", local trusted SQL certificate).
        var problems = ProductionReadiness.Check(Settings(new()
        {
            ["AllowedHosts"] = "*",
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=H;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;",
        }));
        Assert.True(problems.Count >= 4);
    }

    [Fact]
    public void An_explicit_override_allows_a_private_sql_certificate_and_push_needs_a_real_contact()
    {
        var values = Safe();
        values["ConnectionStrings:DefaultConnection"] += ";TrustServerCertificate=True";
        values["Production:AllowUntrustedSqlCertificate"] = "true";
        Assert.Empty(ProductionReadiness.Check(Settings(values)));

        values["Push:PrivateKey"] = "set";
        values["Push:Subject"] = "mailto:operations@example.org";
        Assert.Contains(ProductionReadiness.Check(Settings(values)), problem => problem.Contains("Push:Subject"));
    }
}
