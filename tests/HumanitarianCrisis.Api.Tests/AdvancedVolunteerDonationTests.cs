using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class AdvancedVolunteerDonationTests
{
    [Fact]
    public async Task Volunteer_profile_matching_assignment_acceptance_progress_and_completion_are_audited()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, userId) = await SeedRequestAsync(app, "Pending", "Rescue", "Water rescue support is needed.");
        await AddRoleAsync(app, RecoveryApplication.ExistingEmail, "Coordinator");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client));

        var startsAt = DateTimeOffset.UtcNow.AddHours(2);
        var endsAt = startsAt.AddHours(2);
        using var profileSave = await client.PutAsJsonAsync("/api/volunteers/me", new
        {
            skills = "Water rescue, first aid",
            district = "North District",
            locationNotes = "Synthetic response area",
            available = true,
            availableFrom = startsAt.AddHours(-1),
            availableUntil = endsAt.AddHours(1)
        });
        Assert.Equal(HttpStatusCode.NoContent, profileSave.StatusCode);

        int profileId;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            profileId = await db.VolunteerProfiles.Where(row => row.UserId == userId)
                .Select(row => row.Id).SingleAsync();
        }

        using var verify = await client.PutAsync($"/api/volunteers/{profileId}/verification", null);
        Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);

        var assignmentBody = new
        {
            emergencyRequestId = requestId,
            task = "Support a synthetic rescue exercise",
            scheduledStart = startsAt,
            scheduledEnd = endsAt,
            note = "Synthetic task"
        };
        using var beforeApproval = await client.PostAsJsonAsync($"/api/volunteers/{profileId}/assignments", assignmentBody);
        Assert.Equal(HttpStatusCode.Conflict, beforeApproval.StatusCode);

        await SetRequestStatusAsync(app, requestId, "Approved");
        var matchUrl = $"/api/volunteers/requests/{requestId}/matches?scheduledStart={Uri.EscapeDataString(startsAt.ToString("O"))}&scheduledEnd={Uri.EscapeDataString(endsAt.ToString("O"))}";
        using var matches = await client.GetAsync(matchUrl);
        Assert.Equal(HttpStatusCode.OK, matches.StatusCode);
        using var matchJson = JsonDocument.Parse(await matches.Content.ReadAsStringAsync());
        Assert.True(matchJson.RootElement.GetProperty("advisoryOnly").GetBoolean());
        Assert.True(matchJson.RootElement.GetProperty("humanApprovalRequired").GetBoolean());
        var suggestion = Assert.Single(matchJson.RootElement.GetProperty("suggestions").EnumerateArray());
        Assert.Equal("Recovery test user", suggestion.GetProperty("fullName").GetString());
        Assert.Contains(suggestion.GetProperty("reasons").EnumerateArray(),
            row => row.GetString()!.Contains("skills match the Rescue request", StringComparison.Ordinal));

        using var create = await client.PostAsJsonAsync($"/api/volunteers/{profileId}/assignments", assignmentBody);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var assignmentId = createJson.RootElement.GetProperty("id").GetInt32();
        await using (var noticeScope = app.Services.CreateAsyncScope())
        {
            // The volunteer is told about the assignment through the notification outbox, exactly once.
            var notices = await noticeScope.ServiceProvider.GetRequiredService<HumanitarianCrisis.Api.Data.ApplicationDbContext>()
                .OutboxEvents.Where(row => row.EventKey == $"volunteer-assigned:{assignmentId}").ToListAsync();
            Assert.Contains("new volunteer assignment", Assert.Single(notices).PayloadJson);
        }

        using var overlap = await client.PostAsJsonAsync($"/api/volunteers/{profileId}/assignments", assignmentBody);
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

        using var startTooSoon = await client.PutAsJsonAsync($"/api/volunteers/assignments/{assignmentId}/status",
            new { action = "Start" });
        Assert.Equal(HttpStatusCode.Conflict, startTooSoon.StatusCode);
        using var accept = await client.PutAsJsonAsync($"/api/volunteers/assignments/{assignmentId}/status",
            new { action = "Accept" });
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        using var start = await client.PutAsJsonAsync($"/api/volunteers/assignments/{assignmentId}/status",
            new { action = "Start" });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using var complete = await client.PutAsJsonAsync($"/api/volunteers/assignments/{assignmentId}/status",
            new { action = "Complete" });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        using var history = await client.GetAsync($"/api/volunteers/assignments/{assignmentId}/history");
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var historyRows = await history.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { "Assigned", "Accept", "Start", "Complete" },
            historyRows.EnumerateArray().Select(row => row.GetProperty("action").GetString()).ToArray());
    }

    [Fact]
    public async Task Volunteer_with_an_expired_availability_window_is_not_suggested_or_assignable()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, userId) = await SeedRequestAsync(app, "Approved", "Rescue", "Water rescue support is needed.");
        await AddRoleAsync(app, RecoveryApplication.ExistingEmail, "Coordinator");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client));

        // The Available flag stays on, but the recorded window ended yesterday.
        using var profileSave = await client.PutAsJsonAsync("/api/volunteers/me", new
        {
            skills = "Water rescue, first aid",
            district = "North District",
            available = true,
            availableFrom = DateTimeOffset.UtcNow.AddDays(-2),
            availableUntil = DateTimeOffset.UtcNow.AddDays(-1)
        });
        Assert.Equal(HttpStatusCode.NoContent, profileSave.StatusCode);
        int profileId;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            profileId = await db.VolunteerProfiles.Where(row => row.UserId == userId).Select(row => row.Id).SingleAsync();
        }
        using var verify = await client.PutAsync($"/api/volunteers/{profileId}/verification", null);
        Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);

        var startsAt = DateTimeOffset.UtcNow.AddHours(2);
        var endsAt = startsAt.AddHours(2);
        using var matches = await client.GetAsync($"/api/volunteers/requests/{requestId}/matches?scheduledStart={Uri.EscapeDataString(startsAt.ToString("O"))}&scheduledEnd={Uri.EscapeDataString(endsAt.ToString("O"))}");
        Assert.Equal(HttpStatusCode.OK, matches.StatusCode);
        using var matchJson = JsonDocument.Parse(await matches.Content.ReadAsStringAsync());
        Assert.Empty(matchJson.RootElement.GetProperty("suggestions").EnumerateArray());

        using var assign = await client.PostAsJsonAsync($"/api/volunteers/{profileId}/assignments", new
        {
            emergencyRequestId = requestId,
            task = "Support a synthetic rescue exercise",
            scheduledStart = startsAt,
            scheduledEnd = endsAt,
            note = "Synthetic task"
        });
        Assert.Equal(HttpStatusCode.Conflict, assign.StatusCode);
        Assert.Contains("not available for the full selected schedule", await assign.Content.ReadAsStringAsync());
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.VolunteerAssignments.AnyAsync(row => row.VolunteerProfileId == profileId));
        }
    }

    [Fact]
    public async Task Donations_campaigns_material_movements_expenditure_and_audit_require_human_review()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var organizationId = await SeedOrganizationAsync(app);
        var (requestId, _) = await SeedRequestAsync(app, "Approved", "Food", "Synthetic food assistance case.");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client));

        var materialPayload = new
        {
            reliefOrganizationId = organizationId,
            donorName = "Synthetic donor",
            campaignId = (int?)null,
            kind = "Material",
            description = "Sealed water containers",
            quantity = 10,
            unit = "boxes",
            emergencyRequestId = (int?)null
        };
        using var firstDonation = await client.PostAsJsonAsync("/api/donations", materialPayload);
        Assert.Equal(HttpStatusCode.Created, firstDonation.StatusCode);
        using var firstJson = JsonDocument.Parse(await firstDonation.Content.ReadAsStringAsync());
        var materialId = firstJson.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("PendingReview", firstJson.RootElement.GetProperty("status").GetString());

        using var duplicate = await client.PostAsJsonAsync("/api/donations", materialPayload);
        Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode);
        using var duplicateJson = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.True(duplicateJson.RootElement.GetProperty("flaggedForReview").GetBoolean());
        using var myDonations = await client.GetAsync("/api/donations/mine");
        Assert.Equal(HttpStatusCode.OK, myDonations.StatusCode);
        Assert.Equal(2, (await myDonations.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        using var forbiddenList = await client.GetAsync("/api/donations");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);
        using var forbiddenApproval = await client.PutAsJsonAsync($"/api/donations/{materialId}/review",
            new { action = "Approve", note = "Not authorized" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenApproval.StatusCode);

        await AddRoleAsync(app, RecoveryApplication.ExistingEmail, "Admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client));

        using var legacyDonation = await client.PostAsJsonAsync($"/api/organizations/{organizationId}/donations", new
        {
            donorName = "Legacy route synthetic donor",
            campaign = "Legacy route",
            kind = "Material",
            description = "Synthetic legacy endpoint entry",
            quantity = 1,
            unit = "bags",
            emergencyRequestId = (int?)null
        });
        Assert.Equal(HttpStatusCode.Created, legacyDonation.StatusCode);
        using var legacyJson = JsonDocument.Parse(await legacyDonation.Content.ReadAsStringAsync());
        Assert.Equal("PendingReview", legacyJson.RootElement.GetProperty("status").GetString());

        using var unapprovedCollection = await client.PostAsJsonAsync($"/api/donations/{materialId}/collections",
            new { quantity = 1, note = "Must wait for review." });
        Assert.Equal(HttpStatusCode.Conflict, unapprovedCollection.StatusCode);
        using var approveMaterial = await client.PutAsJsonAsync($"/api/donations/{materialId}/review",
            new { action = "Approve", note = "Verified synthetic material record." });
        Assert.Equal(HttpStatusCode.OK, approveMaterial.StatusCode);

        using var beforeCollection = await client.PostAsJsonAsync($"/api/donations/{materialId}/distributions",
            new { quantity = 1, emergencyRequestId = requestId, note = "Not collected yet" });
        Assert.Equal(HttpStatusCode.Conflict, beforeCollection.StatusCode);
        using var collection = await client.PostAsJsonAsync($"/api/donations/{materialId}/collections",
            new { quantity = 6, note = "Synthetic warehouse receipt" });
        Assert.Equal(HttpStatusCode.Created, collection.StatusCode);
        using var distribution = await client.PostAsJsonAsync($"/api/donations/{materialId}/distributions",
            new { quantity = 2, emergencyRequestId = requestId, note = "Synthetic approved request supply" });
        Assert.Equal(HttpStatusCode.Created, distribution.StatusCode);
        using var distributionJson = JsonDocument.Parse(await distribution.Content.ReadAsStringAsync());
        Assert.Equal("PartiallyDistributed", distributionJson.RootElement.GetProperty("status").GetString());
        using var overDistribution = await client.PostAsJsonAsync($"/api/donations/{materialId}/distributions",
            new { quantity = 5, emergencyRequestId = requestId, note = "Exceeds collected stock" });
        Assert.Equal(HttpStatusCode.Conflict, overDistribution.StatusCode);

        var startsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        using var campaignCreate = await client.PostAsJsonAsync("/api/donations/campaigns", new
        {
            name = "Synthetic flood response",
            description = "Test campaign; no real collection.",
            kind = "Monetary",
            targetAmount = 100_000,
            targetUnit = "LKR",
            startsAt,
            endsAt = startsAt.AddDays(2)
        });
        Assert.Equal(HttpStatusCode.Created, campaignCreate.StatusCode);
        using var campaignJson = JsonDocument.Parse(await campaignCreate.Content.ReadAsStringAsync());
        var campaignId = campaignJson.RootElement.GetProperty("id").GetInt32();
        using var approveCampaign = await client.PutAsJsonAsync($"/api/donations/campaigns/{campaignId}/review",
            new { action = "Approve", note = "Approved synthetic campaign." });
        Assert.Equal(HttpStatusCode.OK, approveCampaign.StatusCode);
        using var campaignList = await client.GetAsync("/api/donations/campaigns");
        Assert.Equal(HttpStatusCode.OK, campaignList.StatusCode);
        Assert.Contains((await campaignList.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray(),
            row => row.GetProperty("id").GetInt32() == campaignId);

        using var financialDonation = await client.PostAsJsonAsync("/api/donations", new
        {
            reliefOrganizationId = organizationId,
            donorName = "Second synthetic donor",
            campaignId,
            kind = "Monetary",
            description = "Synthetic bookkeeping entry",
            quantity = 25_000,
            unit = "LKR",
            emergencyRequestId = (int?)null
        });
        Assert.Equal(HttpStatusCode.Created, financialDonation.StatusCode);
        using var financialJson = JsonDocument.Parse(await financialDonation.Content.ReadAsStringAsync());
        var financialId = financialJson.RootElement.GetProperty("id").GetInt32();
        using var approveFinancial = await client.PutAsJsonAsync($"/api/donations/{financialId}/review",
            new { action = "Approve", note = "Verified synthetic financial entry." });
        Assert.Equal(HttpStatusCode.OK, approveFinancial.StatusCode);
        using var receipt = await client.PutAsJsonAsync($"/api/donations/{financialId}/receipt",
            new { note = "Synthetic manual receipt confirmation only." });
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);

        using var campaignProgress = await client.GetAsync($"/api/donations/campaigns/{campaignId}");
        Assert.Equal(HttpStatusCode.OK, campaignProgress.StatusCode);
        using var progressJson = JsonDocument.Parse(await campaignProgress.Content.ReadAsStringAsync());
        Assert.Equal(25_000, progressJson.RootElement.GetProperty("progressAmount").GetDecimal());
        Assert.Equal(25, progressJson.RootElement.GetProperty("progressPercent").GetDouble());
        using var closeCampaign = await client.PutAsJsonAsync($"/api/donations/campaigns/{campaignId}/close",
            new { note = "Synthetic campaign closed after the test." });
        Assert.Equal(HttpStatusCode.OK, closeCampaign.StatusCode);
        using var closedCampaignJson = JsonDocument.Parse(await closeCampaign.Content.ReadAsStringAsync());
        Assert.Equal(25_000, closedCampaignJson.RootElement.GetProperty("progressAmount").GetDecimal());
        using var closedCampaignDonation = await client.PostAsJsonAsync("/api/donations", new
        {
            reliefOrganizationId = organizationId,
            donorName = "Third synthetic donor",
            campaignId,
            kind = "Monetary",
            description = "Contribution to a closed campaign",
            quantity = 100,
            unit = "LKR",
            emergencyRequestId = (int?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, closedCampaignDonation.StatusCode);

        using var expenditure = await client.PostAsJsonAsync("/api/donations/expenditures", new
        {
            amount = 2_500,
            currency = "LKR",
            description = "Synthetic bookkeeping expense",
            campaignId,
            emergencyRequestId = (int?)null
        });
        Assert.Equal(HttpStatusCode.Created, expenditure.StatusCode);
        using var expenditureJson = JsonDocument.Parse(await expenditure.Content.ReadAsStringAsync());
        var expenditureId = expenditureJson.RootElement.GetProperty("id").GetInt32();

        using var viewer = app.Client();
        await app.RegisterAsync(viewer, "viewer@example.invalid");
        viewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(viewer, "viewer@example.invalid"));
        using var pendingExpenditures = await viewer.GetAsync("/api/donations/expenditures");
        Assert.Equal(HttpStatusCode.OK, pendingExpenditures.StatusCode);
        Assert.Empty((await pendingExpenditures.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());

        using var approveExpenditure = await client.PutAsJsonAsync($"/api/donations/expenditures/{expenditureId}/review",
            new { action = "Approve", note = "Reviewed synthetic entry." });
        Assert.Equal(HttpStatusCode.OK, approveExpenditure.StatusCode);
        using var expenditureList = await client.GetAsync("/api/donations/expenditures");
        Assert.Equal(HttpStatusCode.OK, expenditureList.StatusCode);
        Assert.Contains((await expenditureList.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray(),
            row => row.GetProperty("id").GetInt32() == expenditureId);
        using var publicExpenditures = await viewer.GetAsync("/api/donations/expenditures");
        Assert.Equal(HttpStatusCode.OK, publicExpenditures.StatusCode);
        var publishedEntry = Assert.Single((await publicExpenditures.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        Assert.Equal(expenditureId, publishedEntry.GetProperty("id").GetInt32());
        Assert.True(!publishedEntry.TryGetProperty("reviewNote", out var reviewNote)
            || reviewNote.ValueKind == JsonValueKind.Null);

        using var movements = await client.GetAsync($"/api/donations/{materialId}/movements");
        Assert.Equal(HttpStatusCode.OK, movements.StatusCode);
        var movementRows = await movements.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, movementRows.GetArrayLength());

        using var audit = await client.GetAsync("/api/donations/audit");
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
        var auditRows = await audit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(auditRows.EnumerateArray(),
            row => row.GetProperty("action").GetString() == "FlaggedForReview");
        Assert.Contains(auditRows.EnumerateArray(),
            row => row.GetProperty("entityType").GetString() == "Expenditure"
                && row.GetProperty("action").GetString() == "Approve");
    }

    private static async Task<(int RequestId, string UserId)> SeedRequestAsync(
        RecoveryApplication app, string status, string requestType, string description)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = new CrisisReport
        {
            Title = "Synthetic operations exercise",
            Description = "Synthetic test data only.",
            Location = "North District",
            CrisisType = "Flood",
            Severity = "High",
            Status = "Active",
            AffectedPeople = 8
        };
        var request = new EmergencyRequest
        {
            RequesterUserId = user.Id,
            Version = new byte[8],
            CrisisReport = report,
            RequestType = requestType,
            Description = description,
            QuantityRequested = 5,
            UnitOfMeasure = requestType == "Food" ? "boxes" : "people",
            Priority = "High",
            Status = status,
            RequestedAt = DateTime.UtcNow
        };
        db.EmergencyRequests.Add(request);
        await db.SaveChangesAsync();
        return (request.Id, user.Id);
    }

    private static async Task<int> SeedOrganizationAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var organization = new ReliefOrganization { Name = "Synthetic Relief Group", District = "North District" };
        db.ReliefOrganizations.Add(organization);
        await db.SaveChangesAsync();
        return organization.Id;
    }

    private static async Task SetRequestStatusAsync(RecoveryApplication app, int requestId, string status)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var request = await db.EmergencyRequests.FindAsync(requestId)
            ?? throw new InvalidOperationException("Synthetic test request was not created.");
        request.Status = status;
        await db.SaveChangesAsync();
    }

    private static async Task AddRoleAsync(RecoveryApplication app, string email, string role)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var result = await users.AddToRoleAsync(user, role);
        Assert.True(result.Succeeded);
    }

    private static async Task<string> LoginTokenAsync(HttpClient client, string email = RecoveryApplication.ExistingEmail)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = RecoveryApplication.OriginalPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Synthetic login did not return an access token.");
    }
}
