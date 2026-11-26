using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class AnalyticsCacheTests
{
    private const string Password = "Analytics9!";

    private static async Task<int> ReportsCountAsync(HttpClient client, AuthenticationHeaderValue bearer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/operations-analytics");
        request.Headers.Authorization = bearer;
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("kpis").GetProperty("crisisReports").GetInt32();
    }

    private static async Task<(HttpClient Client, AuthenticationHeaderValue Bearer)> CoordinatorAsync(RecoveryApplication app)
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = "coordinator@example.invalid", Email = "coordinator@example.invalid", FullName = "Coordinator" };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, AppRoles.Coordinator)).Succeeded);
        }
        var client = app.Client();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "coordinator@example.invalid", password = Password });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return (client, new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString()));
    }

    private static async Task CreateReportAsync(HttpClient client, AuthenticationHeaderValue bearer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/crisis-reports")
        {
            Content = JsonContent.Create(new { title = "Cache test", description = "Synthetic", location = "Kandy", crisisType = "Flood", severity = "Low", affectedPeople = 1 }),
        };
        request.Headers.Authorization = bearer;
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Analytics_results_are_reused_briefly_so_concurrent_dashboards_share_one_computation()
    {
        using var app = new RecoveryApplication();
        var (client, bearer) = await CoordinatorAsync(app);
        using (client)
        {
            Assert.Equal(0, await ReportsCountAsync(client, bearer));
            await CreateReportAsync(client, bearer);
            Assert.Equal(0, await ReportsCountAsync(client, bearer)); // within the 30 s window
            var concurrent = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ReportsCountAsync(client, bearer)));
            Assert.All(concurrent, count => Assert.Equal(0, count));
        }
    }

    [Fact]
    public async Task Caching_can_be_disabled()
    {
        using var app = new RecoveryApplication(extraSettings: new Dictionary<string, string> { ["Analytics__CacheSeconds"] = "0" });
        var (client, bearer) = await CoordinatorAsync(app);
        using (client)
        {
            Assert.Equal(0, await ReportsCountAsync(client, bearer));
            await CreateReportAsync(client, bearer);
            Assert.Equal(1, await ReportsCountAsync(client, bearer));
        }
    }
}
