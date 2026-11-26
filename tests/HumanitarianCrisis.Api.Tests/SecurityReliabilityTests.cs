using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Controllers;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Middleware;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class SecurityReliabilityTests
{
    [Fact]
    public async Task Auth_endpoints_are_rate_limited_per_client_ip()
    {
        using var app = new RecoveryApplication(syntheticClientIps: true);
        using var client = app.Client();

        for (var index = 0; index < 5; index++)
        {
            using var registration = await RequestFromIpAsync(client,
                () => client.PostAsJsonAsync("/api/auth/register", new
                {
                    fullName = "Rate limited test user",
                    email = $"rate-limit-{index}@example.invalid",
                    password = "Recovery9!"
                }));
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        }

        using var rejectedRegistration = await RequestFromIpAsync(client,
            () => client.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "Rate limited test user",
                email = "rate-limit-extra@example.invalid",
                password = "Recovery9!"
            }));
        Assert.Equal(HttpStatusCode.TooManyRequests, rejectedRegistration.StatusCode);
        Assert.Equal("application/problem+json", rejectedRegistration.Content.Headers.ContentType?.MediaType);

        for (var index = 0; index < 10; index++)
        {
            using var login = await RequestFromIpAsync(client,
                () => client.PostAsJsonAsync("/api/auth/login", new
                {
                    email = "missing@example.invalid",
                    password = "WrongPassword9!"
                }));
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        }

        using var rejectedLogin = await RequestFromIpAsync(client,
            () => client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "missing@example.invalid",
                password = "WrongPassword9!"
            }));
        Assert.Equal(HttpStatusCode.TooManyRequests, rejectedLogin.StatusCode);
    }

    [Fact]
    public async Task Health_errors_and_cors_responses_are_safe_and_consistent()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();

        using var live = await GetFromOriginAsync(client, "/health/live", RecoveryApplication.FrontendOrigin);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(RecoveryApplication.FrontendOrigin, live.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("nosniff", live.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", live.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", live.Headers.GetValues("Referrer-Policy").Single());
        using (var body = JsonDocument.Parse(await live.Content.ReadAsStringAsync()))
        {
            Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
            Assert.Single(body.RootElement.EnumerateObject());
        }

        using var readiness = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, readiness.StatusCode);
        Assert.Equal("Healthy", (await readiness.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("status").GetString());

        using var untrustedOrigin = await GetFromOriginAsync(client, "/health/live", "https://attacker.example");
        Assert.False(untrustedOrigin.Headers.Contains("Access-Control-Allow-Origin"));

        using var notFound = await client.GetAsync("/api/no-such-endpoint");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("application/problem+json", notFound.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await notFound.Content.ReadAsStringAsync());
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Viewer_reports_withhold_citizen_descriptions_and_precise_locations()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginTokenAsync(client));

        using var created = await client.PostAsJsonAsync("/api/crisis-reports", new
        {
            title = "Synthetic private incident",
            description = "Private medical needs and household details.",
            location = "Synthetic address, house 42",
            crisisType = "Flood",
            severity = "High",
            affectedPeople = 5
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var reportId = createdJson.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Synthetic address, house 42", createdJson.RootElement.GetProperty("location").GetString());

        using var publicList = await client.GetAsync("/api/crisis-reports");
        Assert.Contains("no-store", publicList.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var publicReports = await publicList.Content.ReadFromJsonAsync<JsonElement[]>() ?? [];
        var publicReport = Assert.Single(publicReports);
        Assert.Equal(JsonValueKind.Null, publicReport.GetProperty("description").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicReport.GetProperty("location").ValueKind);
        using var publicDetail = await client.GetAsync($"/api/crisis-reports/{reportId}");
        using var publicDetailJson = JsonDocument.Parse(await publicDetail.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, publicDetailJson.RootElement.GetProperty("description").ValueKind);

        await PromoteToCoordinatorAsync(app);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginTokenAsync(client));
        using var staffDetail = await client.GetAsync($"/api/crisis-reports/{reportId}");
        using var staffJson = JsonDocument.Parse(await staffDetail.Content.ReadAsStringAsync());
        Assert.Equal("Private medical needs and household details.", staffJson.RootElement.GetProperty("description").GetString());
        Assert.Equal("Synthetic address, house 42", staffJson.RootElement.GetProperty("location").GetString());
    }

    [Fact]
    public async Task Unhandled_errors_return_problem_details_without_exception_messages()
    {
        var handler = new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance);
        using var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .BuildServiceProvider();
        var context = new DefaultHttpContext();
        context.RequestServices = services;
        context.Request.Path = "/api/synthetic";
        context.Request.QueryString = new QueryString("?token=must-not-be-reflected");
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("database password must-not-be-reflected"),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        var content = body.RootElement.GetRawText();
        Assert.Contains("The request could not be completed.", content, StringComparison.Ordinal);
        Assert.Contains("/api/synthetic", content, StringComparison.Ordinal);
        Assert.DoesNotContain("database password", content, StringComparison.Ordinal);
        Assert.DoesNotContain("must-not-be-reflected", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Requests_abandoned_by_the_client_are_not_reported_as_server_errors()
    {
        var handler = new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance);
        using var aborted = new CancellationTokenSource();
        aborted.Cancel();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        context.Response.Body = new MemoryStream();

        // SqlClient reports its own cancellation as a SqlException, not OperationCanceledException.
        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("Operation cancelled by user."), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public void Sql_error_lookup_ignores_exception_chains_without_a_sql_error()
    {
        // SqlException cannot be constructed in a unit test; the wrapped-deadlock case is verified on
        // SQL Server by the concurrent-allocation check in tests/e2e/e2e-api.mjs.
        Assert.Null(HumanitarianCrisis.Api.Data.SqlErrors.Number(new InvalidOperationException("no sql here")));
        Assert.False(HumanitarianCrisis.Api.Data.SqlErrors.IsConcurrencyConflict(new InvalidOperationException("x", new TimeoutException())));
    }

    private static async Task<HttpResponseMessage> RequestFromIpAsync(
        HttpClient client,
        Func<Task<HttpResponseMessage>> send)
    {
        client.DefaultRequestHeaders.Remove("X-Test-Client-IP");
        client.DefaultRequestHeaders.Add("X-Test-Client-IP", "198.51.100.24");
        return await send();
    }

    private static async Task<HttpResponseMessage> GetFromOriginAsync(
        HttpClient client,
        string path,
        string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", origin);
        return await client.SendAsync(request);
    }

    private static async Task<string> LoginTokenAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = RecoveryApplication.ExistingEmail,
            password = RecoveryApplication.OriginalPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Synthetic login did not return an access token.");
    }

    private static async Task PromoteToCoordinatorAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic security test account was not created.");
        var result = await users.AddToRoleAsync(user, "Coordinator");
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
    }
}
