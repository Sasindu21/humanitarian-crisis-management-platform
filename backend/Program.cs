
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using HumanitarianCrisis.Api;
using HumanitarianCrisis.Api.Analytics;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Health;
using HumanitarianCrisis.Api.Middleware;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Operations.Triage;
using HumanitarianCrisis.Api.Services;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Isolated end-to-end test mode (tests/e2e/e2e-api.mjs). Both switches must agree, the database must be a
// disposable local HUMANAID_E2E_* database, and notifications are captured on loopback instead of sent.
var isE2eEnvironment = builder.Environment.IsEnvironment("E2E");
if (isE2eEnvironment != builder.Configuration.GetValue<bool>("Testing:E2E"))
    throw new InvalidOperationException("The E2E environment and Testing:E2E flag must be enabled together.");
if (isE2eEnvironment)
{
    E2eTestSafety.ValidateConnectionString(builder.Configuration.GetConnectionString("DefaultConnection"));
    E2eTestSafety.ValidateCaptureEndpoint(builder.Configuration["Testing:CaptureUri"]);
}

var corsOrigins = new List<string>();
foreach (var configuredOrigin in builder.Configuration.GetSection("Cors:AllowedOrigins")
             .GetChildren().Select(section => section.Value))
{
    if (string.IsNullOrWhiteSpace(configuredOrigin)) continue;
    if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var origin)
        || origin.UserInfo.Length != 0
        || origin.AbsolutePath != "/"
        || origin.Query.Length != 0
        || origin.Fragment.Length != 0
        || (origin.Scheme != Uri.UriSchemeHttps
            && !((builder.Environment.IsDevelopment() || isE2eEnvironment)
                && origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)))
        throw new InvalidOperationException(
            "Cors:AllowedOrigins must contain exact HTTPS origins; HTTP loopback is allowed only in Development.");
    corsOrigins.Add(origin.GetLeftPart(UriPartial.Authority));
}
var allowedCorsOrigins = corsOrigins.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
var trustedProxyAddresses = new List<IPAddress>();
foreach (var configuredAddress in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies")
             .GetChildren().Select(section => section.Value))
{
    if (string.IsNullOrWhiteSpace(configuredAddress)) continue;
    if (!IPAddress.TryParse(configuredAddress, out var address))
        throw new InvalidOperationException("ForwardedHeaders:KnownProxies must contain IP addresses.");
    trustedProxyAddresses.Add(address);
}
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var address in trustedProxyAddresses) options.KnownProxies.Add(address);
});

// HUMANAID Email Service
builder.Services.AddScoped<HumanitarianCrisis.Api.Services.SmtpEmailSender>();
builder.Services.AddScoped<IEmailSender>(services => services.GetRequiredService<SmtpEmailSender>());
builder.Services.AddSingleton(TimeProvider.System);
// Lets the request-history recorder attribute timeline entries to the signed-in actor.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<PasswordResetQueue>();
builder.Services.AddHostedService<PasswordResetEmailWorker>();
builder.Services.AddOptions<PasswordResetOptions>()
    .Bind(builder.Configuration.GetSection("PasswordReset"))
    .Validate(options => PasswordResetOptions.IsValidOrigin(options.FrontendOrigin,
            builder.Environment.IsDevelopment() || isE2eEnvironment),
        "PasswordReset:FrontendOrigin must be an HTTPS origin; HTTP loopback is allowed only in Development.")
    .ValidateOnStart();
if (builder.Environment.IsProduction() && ProductionReadiness.Check(builder.Configuration) is { Count: > 0 } productionProblems)
    throw new InvalidOperationException(
        "The Production configuration is not safe to run:" + Environment.NewLine + " - "
        + string.Join(Environment.NewLine + " - ", productionProblems));

var dataProtection = builder.Services.AddDataProtection().SetApplicationName("HUMANAID");
// Persist keys outside the app folder in production so reset tokens survive restarts and redeployments.
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromMinutes(30));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)) : 60;
        context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests.",
                    Detail = "Please wait before trying again."
                }
            });
    };
    // Restrict the global budget to recovery endpoints so other operations are unaffected.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()
            ?.PolicyName is "password-forgot" or "password-reset"
        ? RateLimitPartition.GetFixedWindowLimiter("password-recovery", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        })
        : RateLimitPartition.GetNoLimiter("other"));
    options.AddPolicy("password-forgot", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0
        }));
    options.AddPolicy("password-reset", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10, Window = TimeSpan.FromMinutes(15), QueueLimit = 0
        }));
    options.AddPolicy("auth-login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10, Window = TimeSpan.FromMinutes(15), QueueLimit = 0
        }));
    options.AddPolicy("geocoding", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("push-subscriptions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("evidence-upload", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("assistant", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("push-test", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("auth-register", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0
        }));
});

// =====================================================
// 1. Register API Services
// =====================================================

builder.Services.AddControllers();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(allowedCorsOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Retry-After")));
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
// Decorator: short-lived cache with gated misses so concurrent dashboards share one computation.
builder.Services.AddOptions<AnalyticsCacheOptions>().Bind(builder.Configuration.GetSection(AnalyticsCacheOptions.Section));
builder.Services.AddScoped<OperationsAnalyticsService>();
builder.Services.AddScoped<IOperationsAnalyticsService, CachedOperationsAnalyticsService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("official-weather", client =>
{
    client.BaseAddress = new Uri("https://was.meteo.gov.lk");
    client.Timeout = TimeSpan.FromSeconds(8);
    client.MaxResponseContentBufferSize = 1_048_576;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

// =====================================================
// 2. OpenAPI + Swagger JWT Bearer Support
// =====================================================

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(
        (document, context, cancellationToken) =>
        {
            document.Components ??= new OpenApiComponents();

            document.Components.SecuritySchemes ??=
                new Dictionary<string, IOpenApiSecurityScheme>();

            // Register HTTP Bearer authentication.
            document.Components.SecuritySchemes["Bearer"] =
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description =
                        "Enter your JWT access token."
                };

            // Add Swagger security requirements only
            // to the development test endpoints.
            string[] protectedPaths =
            {
                "/api/auth/test/me",
                "/api/auth/test/admin"
            };

            foreach (var protectedPath in protectedPaths)
            {
                if (!document.Paths.TryGetValue(
                    protectedPath,
                    out var pathItem))
                {
                    continue;
                }

                if (pathItem.Operations == null)
                {
                    continue;
                }

                foreach (var operation
                    in pathItem.Operations.Values)
                {
                    operation.Security ??=
                        new List<OpenApiSecurityRequirement>();

                    operation.Security.Add(
                        new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference(
                                "Bearer",
                                document)] = new List<string>()
                        });
                }
            }

            return Task.CompletedTask;
        });
});

// =====================================================
// 3. SQL Server Database Connection
// =====================================================

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "DefaultConnection is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(
    (services, options) => options.UseSqlServer(connectionString)
        .AddInterceptors(services.GetRequiredService<OutboxSignalInterceptor>()));

// Event-driven notifications: transactional outbox + background dispatcher (Observer subscribers).
builder.Services.AddOptions<OutboxOptions>().Bind(builder.Configuration.GetSection(OutboxOptions.Section));
builder.Services.AddSingleton<OutboxSignal>();
builder.Services.AddTransient<OutboxSignalInterceptor>();
builder.Services.AddScoped<IOutboxEventSubscriber, InAppNotificationSubscriber>();
// External channels (Observer + Strategy): email and SMS deliveries recorded on the ledger.
builder.Services.AddOptions<SmsOptions>().Bind(builder.Configuration.GetSection(SmsOptions.Section));
builder.Services.AddHttpClient(SmsSenderFactory.HttpClientName, (services, client) =>
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(
        services.GetRequiredService<Microsoft.Extensions.Options.IOptions<SmsOptions>>().Value.TimeoutSeconds, 2, 30)));
builder.Services.AddSingleton<ISmsSender>(SmsSenderFactory.Create);
builder.Services.AddScoped<INotificationChannel, EmailNotificationChannel>();
builder.Services.AddScoped<INotificationChannel, SmsNotificationChannel>();
// Browser push (Web Push + VAPID). Disabled until Push:Subject, Push:PublicKey and Push:PrivateKey are set.
builder.Services.AddOptions<PushOptions>().Bind(builder.Configuration.GetSection(PushOptions.Section))
    .Validate(push => string.IsNullOrEmpty(push.PrivateKey) || push.IsConfigured,
        "Push is partially configured: Push:Subject must be mailto: or https, and the VAPID keys must be a P-256 pair in base64url.")
    .ValidateOnStart();
builder.Services.AddHttpClient(VapidWebPushSender.HttpClientName, (services, client) =>
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(
        services.GetRequiredService<Microsoft.Extensions.Options.IOptions<PushOptions>>().Value.TimeoutSeconds, 2, 30)))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
builder.Services.AddSingleton<IWebPushSender, VapidWebPushSender>();
if (isE2eEnvironment)
{
    // Capture-only senders: no real email, SMS or Web Push provider is contacted, and any other
    // outbound HttpClient request to a non-loopback host is rejected before it is sent.
    builder.Services.RemoveAll<IEmailSender>();
    builder.Services.AddSingleton<E2eCapturingNotificationSender>();
    builder.Services.AddSingleton<IEmailSender>(services => services.GetRequiredService<E2eCapturingNotificationSender>());
    builder.Services.RemoveAll<ISmsSender>();
    builder.Services.AddSingleton<ISmsSender>(services => services.GetRequiredService<E2eCapturingNotificationSender>());
    builder.Services.RemoveAll<IWebPushSender>();
    builder.Services.AddSingleton<IWebPushSender>(services => services.GetRequiredService<E2eCapturingNotificationSender>());
    builder.Services.AddSingleton<IHttpMessageHandlerBuilderFilter, E2eLoopbackOnlyHttpMessageHandlerBuilderFilter>();
}
builder.Services.AddScoped<INotificationChannel, PushNotificationChannel>();
builder.Services.AddScoped<IOutboxEventSubscriber, ExternalChannelSubscriber>();

// Geocoding through OpenStreetMap Nominatim with caching (memory cache registered above), throttling and timeouts.
builder.Services.AddOptions<GeocodingOptions>().Bind(builder.Configuration.GetSection(GeocodingOptions.Section));
builder.Services.AddHttpClient(GeocodingOptions.HttpClientName, (services, client) =>
{
    var geocoding = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeocodingOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(geocoding.TimeoutSeconds, 2, 20));
    client.DefaultRequestHeaders.UserAgent.ParseAdd(geocoding.UserAgent);
});
builder.Services.AddSingleton<IGeocodingService, NominatimGeocodingService>();
// Road distance and travel time via an OSRM routing server, with a straight-line fallback.
builder.Services.AddOptions<RoutingOptions>().Bind(builder.Configuration.GetSection(RoutingOptions.Section));
builder.Services.AddHttpClient(RoutingOptions.HttpClientName, (services, client) =>
{
    var routing = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RoutingOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(routing.TimeoutSeconds, 2, 20));
    client.DefaultRequestHeaders.UserAgent.ParseAdd(routing.UserAgent);
    client.MaxResponseContentBufferSize = 1_048_576;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
builder.Services.AddSingleton<IRoutingService, OsrmRoutingService>();
builder.Services.AddScoped<AdministrativeReferenceImporter>();
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddHostedService<OutboxDispatcher>();

// AI triage: Strategy + Factory, with a Repository for the review aggregate.
builder.Services.AddOptions<TriageOptions>().Bind(builder.Configuration.GetSection(TriageOptions.Section));
builder.Services.AddSingleton<ITriageStrategy, RuleBasedTriageStrategy>();
builder.Services.AddSingleton<ITriageStrategy, CategoryBaselineTriageStrategy>();
builder.Services.AddSingleton<ITriageStrategyFactory, TriageStrategyFactory>();
builder.Services.AddScoped<ITriageRepository, EfTriageRepository>();
builder.Services.AddScoped<HumanitarianCrisis.Api.Operations.ResourceRecommendationService>();

// =====================================================
// 4. ASP.NET Core Identity
// =====================================================

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(
        options =>
        {
            options.User.RequireUniqueEmail = true;

            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;

            options.Lockout.DefaultLockoutTimeSpan =
                TimeSpan.FromMinutes(15);

            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.AllowedForNewUsers = true;
        })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// =====================================================
// 5. JWT Settings From User Secrets
// =====================================================

var jwtKey = builder.Configuration["Jwt:Key"];

var jwtIssuer = builder.Configuration["Jwt:Issuer"];

var jwtAudience = builder.Configuration["Jwt:Audience"];

if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "JWT signing key is not configured.");
}

if (string.IsNullOrWhiteSpace(jwtIssuer))
{
    throw new InvalidOperationException(
        "JWT issuer is not configured.");
}

if (string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "JWT audience is not configured.");
}

byte[] jwtKeyBytes;

try
{
    jwtKeyBytes = Convert.FromBase64String(jwtKey);
}
catch (FormatException ex)
{
    throw new InvalidOperationException(
        "JWT signing key must be valid Base64.",
        ex);
}

if (jwtKeyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must be at least 32 bytes.");
}

// =====================================================
// 6. JWT Bearer Authentication
// =====================================================

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(jwtKeyBytes),

                RequireSignedTokens = true,

                ValidateLifetime = true,
                RequireExpirationTime = true,

                ClockSkew = TimeSpan.Zero,

                RoleClaimType = "role",
                NameClaimType = "sub"
            };

        // A password reset changes the Identity security stamp. Validate it for every JWT
        // so access issued before the reset cannot keep accessing the account for an hour.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var id = context.Principal?.FindFirstValue("sub");
                var stamp = context.Principal?.FindFirstValue("security_stamp");
                var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var user = id is null ? null : await users.FindByIdAsync(id);
                if (user is null || user.DeactivatedAt is not null || string.IsNullOrEmpty(stamp)
                    || !string.Equals(stamp, await users.GetSecurityStampAsync(user), StringComparison.Ordinal))
                    context.Fail("The session is no longer valid. Please sign in again.");
            }
        };
    });

// =====================================================
// 7. Authorization
// =====================================================

builder.Services.AddAuthorization();

// =====================================================
// 8. Build Application
// =====================================================

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=()";
    context.Response.Headers["X-Permitted-Cross-Domain-Policies"] = "none";
    if (!app.Environment.IsDevelopment())
    {
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; "
            + "script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: "
            + "https://tile.openstreetmap.org https://*.tile.openstreetmap.org https://*.tile.openstreetmap.fr; "
            + "font-src 'self' data:; connect-src 'self' https://was.meteo.gov.lk";
    }
    // Browsers must always fetch the newest service worker so fixes reach installed clients.
    if (context.Request.Path.Equals("/sw.js", StringComparison.Ordinal))
        context.Response.Headers.CacheControl = "no-cache";
    if (context.Request.Path.StartsWithSegments("/reset-password")
        || context.Request.Path.Equals("/api/auth/forgot-password", StringComparison.OrdinalIgnoreCase)
        || context.Request.Path.Equals("/api/auth/reset-password", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers.XContentTypeOptions = "nosniff";
    }
    await next();
});
if (isE2eEnvironment)
    app.Logger.LogInformation("E2E local-only mode enabled: disposable SQL target validated; capture-only notifications and loopback HTTP guard active.");
// The E2E harness talks plain HTTP on loopback only; every other environment keeps HSTS/redirect as before.
if (!app.Environment.IsDevelopment() && !isE2eEnvironment) app.UseHsts();
if (!isE2eEnvironment) app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

if (app.Configuration.GetValue<bool>("Operations:MigrateOnStartup"))
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    await migrationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}

// =====================================================
// 9. Seed HUMANAID Roles
// =====================================================

await IdentityRoleSeeder.SeedRolesAsync(app.Services);

if ((app.Environment.IsDevelopment() || isE2eEnvironment) &&
    app.Configuration["Operations:GrantAdminEmail"] is { Length: > 0 } adminEmail)
{
    await using var adminScope = app.Services.CreateAsyncScope();
    var users = adminScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var admin = await users.FindByEmailAsync(adminEmail)
        ?? throw new InvalidOperationException("Register the local development administrator before granting the role.");
    if (!await users.IsInRoleAsync(admin, "Admin") && !(await users.AddToRoleAsync(admin, "Admin")).Succeeded)
        throw new InvalidOperationException("Unable to assign the local development administrator role.");
}

// =====================================================
// 10. Swagger UI
// =====================================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Humanitarian Crisis API v1"
        );

        options.RoutePrefix = "swagger";
    });
}

// =====================================================
// 11. Request Pipeline
// =====================================================
app.UseRouting();
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var isMutation = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
        || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
    var isStaff = context.User.IsStaff();
    if (!isMutation || !isStaff || !context.Request.Path.StartsWithSegments("/api"))
    {
        await next();
        return;
    }

    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger("AdministrativeAudit");
    var actorId = context.User.FindFirstValue("sub")
        ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? "unknown";
    var endpoint = context.GetEndpoint()?.DisplayName ?? "unmatched";
    try
    {
        await next();
        logger.LogInformation(
            "Authorized staff mutation completed. ActorId={ActorId} Method={Method} Endpoint={Endpoint} StatusCode={StatusCode} TraceId={TraceId}",
            actorId, method, endpoint, context.Response.StatusCode, context.TraceIdentifier);
    }
    catch
    {
        logger.LogInformation(
            "Authorized staff mutation failed. ActorId={ActorId} Method={Method} Endpoint={Endpoint} TraceId={TraceId}",
            actorId, method, endpoint, context.TraceIdentifier);
        throw;
    }
});

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = static async (context, report) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() });
    }
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = static async (context, report) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() });
    }
});

app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api")
        || Path.HasExtension(context.Request.Path))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    var index = Path.Combine(app.Environment.WebRootPath, "index.html");
    if (!File.Exists(index))
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsync("Build the frontend before starting the website.");
        return;
    }
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.SendFileAsync(index);
});

// =====================================================
// 12. Development-Only Authorization Tests
// =====================================================

if (app.Environment.IsDevelopment())
{
    // Any authenticated user can access this endpoint.
    app.MapGet(
        "/api/auth/test/me",
        (ClaimsPrincipal user) =>
        {
            return Results.Ok(new
            {
                message = "JWT authentication successful.",
                userId = user.FindFirst("sub")?.Value,
                roles = user.FindAll("role")
                    .Select(claim => claim.Value)
                    .ToArray()
            });
        })
        .RequireAuthorization();

    // Only users with the Admin role can access this.
    app.MapGet(
        "/api/auth/test/admin",
        () =>
        {
            return Results.Ok(new
            {
                message = "Admin authorization successful."
            });
        })
        .RequireAuthorization(
            new AuthorizeAttribute
            {
                Roles = "Admin"
            });
}

// =====================================================
// 13. Run Application
// =====================================================

await app.RunAsync();
if (isE2eEnvironment)
    app.Logger.LogInformation("E2E_LOOPBACK_HTTP_BLOCKED={BlockedRequests}", E2eLoopbackOnlyHttpMessageHandler.BlockedRequests);

public partial class Program { }
