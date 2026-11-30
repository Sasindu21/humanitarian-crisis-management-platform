using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class RequestListRegressionTests
{
    [Fact]
    public async Task Citizen_lists_and_details_include_ai_review_state_without_exposing_another_owners_requests()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        foreach (var endpoint in new[] { "/api/emergency-requests", "/api/emergency-requests/mine" })
        {
            using var response = await client.GetAsync(endpoint);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var row = Assert.Single(body.EnumerateArray());
            Assert.Equal(id, row.GetProperty("id").GetInt32());
            Assert.Equal("Approved", row.GetProperty("aiReviewState").GetString());
        }
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/emergency-requests/{id}");
        Assert.Equal("Approved", detail.GetProperty("aiReviewState").GetString());
        int crisisId;
        using (var scope = app.Services.CreateScope())
            crisisId = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EmergencyRequests
                .Where(row => row.Id == id).Select(row => row.CrisisReportId).SingleAsync();
        using var create = await client.PostAsJsonAsync("/api/emergency-requests", new
        { crisisReportId = crisisId, requestType = "Food", description = "Synthetic unassessed request",
            quantityRequested = 1, unitOfMeasure = "packs", priority = "Medium" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var pending = await create.Content.ReadFromJsonAsync<JsonElement>();
        var pendingDetail = await client.GetFromJsonAsync<JsonElement>($"/api/emergency-requests/{pending.GetProperty("id").GetInt32()}");
        Assert.Equal("NotAssessed", pendingDetail.GetProperty("aiReviewState").GetString());

        await app.RegisterAsync(client, "request-list-other@example.invalid");
        await RequestTimelineTests.SignInAsync(client, "request-list-other@example.invalid");
        var otherList = await client.GetFromJsonAsync<JsonElement>("/api/emergency-requests/mine");
        Assert.Empty(otherList.EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/emergency-requests/{id}")).StatusCode);
    }
}
