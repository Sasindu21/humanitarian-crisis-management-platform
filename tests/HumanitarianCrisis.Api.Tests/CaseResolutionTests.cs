using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class CaseResolutionTests
{
    [Fact]
    public async Task Citizen_cannot_merge_or_close_cases()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await Transition(client, id, "Cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Merge(client, id, id + 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/case-workflow/{id}/merge-candidates")).StatusCode);
    }

    [Fact]
    public async Task Merge_preserves_both_records_evidence_history_and_highest_priority_without_adding_quantities()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, targetId) = await Setup(app, client);
        int recommendationId;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var source = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            source.Priority = "Critical";
            source.IsEscalated = true;
            var recommendation = await db.TriageRecommendations.SingleAsync(row => row.EmergencyRequestId == sourceId);
            recommendation.State = "Pending";
            recommendationId = recommendation.Id;
            db.RequestEvidence.Add(new RequestEvidence { EmergencyRequestId = sourceId, FileName = "original.pdf",
                Sha256 = "synthetic-hash", Data = [1], Size = 1, UploadedBy = source.RequesterUserId! });
            await db.SaveChangesAsync();
        }
        var matches = await client.GetFromJsonAsync<JsonElement>($"/api/case-workflow/{sourceId}/merge-candidates");
        Assert.Contains(matches.EnumerateArray(), row => row.GetProperty("id").GetInt32() == targetId);
        using var response = await Merge(client, sourceId, targetId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(2, await db.EmergencyRequests.CountAsync());
            var source = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            var target = await db.EmergencyRequests.SingleAsync(row => row.Id == targetId);
            Assert.Equal(targetId, source.MergedIntoRequestId);
            Assert.Equal("Cancelled", source.Status);
            Assert.Equal("Pending", target.Status);
            Assert.Equal("Critical", target.Priority);
            Assert.True(target.IsEscalated);
            Assert.Equal(5, target.QuantityRequested);
            Assert.Equal(sourceId, (await db.RequestEvidence.SingleAsync()).EmergencyRequestId);
            Assert.Equal(2, await db.CaseWorkflowEvents.CountAsync());
        }
        using var lateReview = await client.PostAsJsonAsync($"/api/triage/{recommendationId}/reviews", new { action = "Approve" });
        Assert.Equal(HttpStatusCode.Conflict, lateReview.StatusCode);
        var timeline = await client.GetStringAsync($"/api/emergency-requests/{sourceId}/timeline");
        Assert.Contains("MergeDuplicate", timeline);
        Assert.Contains("relatedRequestId", timeline);
        using var repeated = await Merge(client, sourceId, targetId);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
    }

    [Theory]
    [InlineData("quantity")]
    [InlineData("type")]
    [InlineData("owner")]
    [InlineData("unit")]
    public async Task Separate_needs_cannot_be_merged(string difference)
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, targetId) = await Setup(app, client);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var target = await db.EmergencyRequests.SingleAsync(row => row.Id == targetId);
            if (difference == "quantity") target.QuantityRequested++;
            if (difference == "type") target.RequestType = "Food";
            if (difference == "unit") target.UnitOfMeasure = "packs";
            if (difference == "owner") target.RequesterUserId = null;
            await db.SaveChangesAsync();
        }
        using var response = await Merge(client, sourceId, targetId);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Merge_rejects_existing_allocations_and_stale_target_versions()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, targetId) = await Setup(app, client);
        using var stale = await Merge(client, sourceId, targetId, targetVersion: new byte[] { 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await AddDelivery(app, sourceId, 1, "Approved");
        using var allocated = await Merge(client, sourceId, targetId);
        Assert.Equal(HttpStatusCode.Conflict, allocated.StatusCode);
        using var scope = app.Services.CreateScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CaseWorkflowEvents.CountAsync());
    }

    [Fact]
    public async Task Completion_requires_delivery_and_produces_audit_notice_and_feedback_access()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, _) = await Setup(app, client);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var request = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            request.Status = "Approved";
            request.AssignedCaseWorkerId = request.RequesterUserId;
            await db.SaveChangesAsync();
        }
        using var start = await Transition(client, sourceId, "StartWork");
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using var missing = await Transition(client, sourceId, "Complete", await Version(client, sourceId));
        Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        await AddDelivery(app, sourceId, 5, "Delivered");
        using var complete = await Transition(client, sourceId, "Complete", await Version(client, sourceId));
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var result = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Fulfilled", result.GetProperty("status").GetString());
        using var feedback = await client.PostAsJsonAsync($"/api/emergency-requests/{sourceId}/feedback", new { rating = 5, comment = "Synthetic completion test" });
        Assert.Equal(HttpStatusCode.Created, feedback.StatusCode);
        var history = await client.GetStringAsync($"/api/emergency-requests/{sourceId}/timeline");
        Assert.Contains("Complete", history);
        Assert.Contains("StartWork", history);
        using var scope2 = app.Services.CreateScope();
        Assert.Equal(2, await scope2.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxEvents.CountAsync());
    }

    [Fact]
    public async Task Cancellation_refuses_unfinished_allocations_and_start_refuses_unapproved_cases()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, _) = await Setup(app, client);
        using var start = await Transition(client, sourceId, "StartWork");
        Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
        await AddDelivery(app, sourceId, 1, "Approved");
        using var cancel = await Transition(client, sourceId, "Cancel");
        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.ResourceAllocations.SingleAsync()).Status = "Cancelled";
            await db.SaveChangesAsync();
        }
        using var accepted = await Transition(client, sourceId, "Cancel");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using var repeated = await Transition(client, sourceId, "Cancel", await Version(client, sourceId));
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
    }

    [Theory]
    [InlineData("Shelter")]
    [InlineData("Rescue")]
    public async Task Shelter_and_rescue_completion_require_recorded_assistance(string type)
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var (sourceId, _) = await Setup(app, client);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var request = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            request.Status = "Approved";
            request.RequestType = type;
            request.UnitOfMeasure = "people";
            await db.SaveChangesAsync();
        }
        using var missing = await Transition(client, sourceId, "Complete");
        Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var request = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            if (type == "Shelter")
                db.ShelterPlacements.Add(new ShelterPlacement { EmergencyRequestId = sourceId, People = 5,
                    Shelter = new Shelter { Name = "Synthetic shelter", District = "Galle", Capacity = 10, Occupied = 5 } });
            else
                db.VolunteerAssignments.Add(new VolunteerAssignment { EmergencyRequestId = sourceId, Task = "Synthetic rescue",
                    Status = "Completed", CompletedAt = DateTimeOffset.UtcNow,
                    VolunteerProfile = new VolunteerProfile { UserId = request.RequesterUserId!, Verified = true } });
            await db.SaveChangesAsync();
        }
        using var accepted = await Transition(client, sourceId, "Complete");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    private static async Task<(int Source, int Target)> Setup(RecoveryApplication app, HttpClient client)
    {
        await app.RegisterAsync(client);
        var sourceId = await RequestTimelineTests.SeedAsync(app);
        int targetId;
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var owner = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
            Assert.True((await users.AddToRoleAsync(owner!, "Coordinator")).Succeeded);
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var source = await db.EmergencyRequests.SingleAsync(row => row.Id == sourceId);
            var target = new EmergencyRequest { RequesterUserId = owner!.Id, CrisisReportId = source.CrisisReportId,
                RequestType = source.RequestType, UnitOfMeasure = source.UnitOfMeasure, QuantityRequested = source.QuantityRequested,
                Description = "Synthetic potential duplicate", Version = new byte[8], Priority = "Low" };
            db.EmergencyRequests.Add(target);
            await db.SaveChangesAsync();
            targetId = target.Id;
        }
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        return (sourceId, targetId);
    }

    private static async Task<byte[]> Version(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/case-workflow/{id}")).GetProperty("version").GetBytesFromBase64();
    private static Task<HttpResponseMessage> Transition(HttpClient client, int id, string action, byte[]? version = null) =>
        client.PostAsJsonAsync($"/api/case-workflow/{id}/transition", new { action, note = "Synthetic resolution reason", version = version ?? new byte[8] });
    private static Task<HttpResponseMessage> Merge(HttpClient client, int sourceId, int targetId, byte[]? targetVersion = null) =>
        client.PostAsJsonAsync($"/api/case-workflow/{sourceId}/merge", new { targetRequestId = targetId, confirmedDuplicate = true,
            note = "Staff confirmed these describe the same need", version = new byte[8], targetVersion = targetVersion ?? new byte[8] });
    private static async Task AddDelivery(RecoveryApplication app, int id, decimal quantity, string status)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.ResourceAllocations.Add(new ResourceAllocation { EmergencyRequestId = id, QuantityAllocated = quantity, Status = status,
            ResourceInventory = new ResourceInventory { StorageLocation = "Synthetic warehouse", QuantityAvailable = 100,
                ResourceType = new ResourceType { Code = Guid.NewGuid().ToString("N")[..20], UnitOfMeasure = "litres",
                    NameEnglish = "Water", NameSinhala = "Water", NameTamil = "Water" } } });
        await db.SaveChangesAsync();
    }
}
