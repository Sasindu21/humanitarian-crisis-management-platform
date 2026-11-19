
using System;
using System.Collections.Generic;
using System.Security.Claims;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// =====================================================
// 1. Register API Services
// =====================================================

builder.Services.AddControllers();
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
    options => options.UseSqlServer(connectionString));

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
    });

// =====================================================
// 7. Authorization
// =====================================================

builder.Services.AddAuthorization();

// =====================================================
// 8. Build Application
// =====================================================

var app = builder.Build();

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

if (app.Environment.IsDevelopment() &&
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

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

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

app.Run();
