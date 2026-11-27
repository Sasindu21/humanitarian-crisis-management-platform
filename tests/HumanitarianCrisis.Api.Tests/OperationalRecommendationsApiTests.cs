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

public sealed class OperationalRecommendationsApiTests
{
    [Fact]
    public async Task Recommendations_rank_live_stock_shelters_and_volunteers_for_staff_only()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, inventoryId, _) = await SeedShelterScenarioAsync(app);

        using var viewerLogin = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        Assert.Equal(HttpStatusCode.OK, viewerLogin.StatusCode);
        var viewerToken = await TokenAsync(viewerLogin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", viewerToken);
        using var forbidden = await client.GetAsync($"/api/triage/{requestId}/recommendations");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        await PromoteToCoordinatorAsync(app, RecoveryApplication.ExistingEmail);
        using var coordinatorLogin = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(coordinatorLogin));

        using var response = await client.GetAsync($"/api/triage/{requestId}/recommendations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;
        Assert.True(root.GetProperty("advisoryOnly").GetBoolean());
        Assert.True(root.GetProperty("humanApprovalRequired").GetBoolean());

        var resource = Assert.Single(root.GetProperty("resources").EnumerateArray());
        Assert.Equal(inventoryId, resource.GetProperty("id").GetInt32());
        Assert.Equal(5, resource.GetProperty("suggestedQuantity").GetDecimal());
        Assert.Contains(resource.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetString()!.Contains("Reported locality matches", StringComparison.Ordinal));

        var shelter = Assert.Single(root.GetProperty("shelters").EnumerateArray());
        Assert.Equal("Local shelter", shelter.GetProperty("name").GetString());
        Assert.Equal(8, shelter.GetProperty("availablePlaces").GetInt32());
        Assert.Contains(shelter.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetString()!.Contains("wheelchair access, medical support", StringComparison.Ordinal));

        var volunteer = Assert.Single(root.GetProperty("volunteers").EnumerateArray());
        Assert.Equal("Recovery test user", volunteer.GetProperty("fullName").GetString());
        Assert.Contains(volunteer.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetString()!.Contains("verified and marked available", StringComparison.Ordinal));

        using var stillPending = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 1,
            note = "Synthetic recommendation test"
        });
        Assert.Equal(HttpStatusCode.Conflict, stillPending.StatusCode);
    }

    [Fact]
    public async Task Only_a_coordinator_approval_allows_allocation_then_dispatch()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, inventoryId, _) = await SeedShelterScenarioAsync(app);
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(login));

        using var viewerAttempt = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 1,
            note = "Unauthorized synthetic attempt"
        });
        Assert.Equal(HttpStatusCode.Forbidden, viewerAttempt.StatusCode);

        await PromoteToCoordinatorAsync(app, RecoveryApplication.ExistingEmail);
        using var coordinatorLogin = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(coordinatorLogin));

        using var beforeApproval = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 1,
            note = "Synthetic pre-approval attempt"
        });
        Assert.Equal(HttpStatusCode.Conflict, beforeApproval.StatusCode);

        using var assessment = await client.PostAsync($"/api/triage/{requestId}", content: null);
        Assert.Equal(HttpStatusCode.Created, assessment.StatusCode);
        using var assessmentBody = JsonDocument.Parse(await assessment.Content.ReadAsStringAsync());
        var assessmentId = assessmentBody.RootElement.GetProperty("id").GetInt32();
        using var approval = await client.PostAsJsonAsync($"/api/triage/{assessmentId}/reviews", new
        {
            action = "Approve",
            priority = (string?)null,
            note = "Coordinator confirmed the need."
        });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);

        using var allocation = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 1,
            note = "Approved synthetic allocation"
        });
        Assert.Equal(HttpStatusCode.Created, allocation.StatusCode);
        using var allocationBody = JsonDocument.Parse(await allocation.Content.ReadAsStringAsync());
        var allocationId = allocationBody.RootElement.GetProperty("id").GetInt32();

        using var dispatch = await client.PutAsJsonAsync($"/api/resource-allocations/{allocationId}/status",
            new { status = "Dispatched" });
        Assert.Equal(HttpStatusCode.NoContent, dispatch.StatusCode);
    }

    [Fact]
    public async Task Allocation_rejects_zero_and_insufficient_stock_without_deducting_inventory()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, inventoryId, _) = await SeedShelterScenarioAsync(app);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var inventory = await db.ResourceInventories.FindAsync(inventoryId);
            Assert.NotNull(inventory);
            inventory.QuantityAvailable = 4;
            await db.SaveChangesAsync();
        }

        await PromoteToCoordinatorAsync(app, RecoveryApplication.ExistingEmail);
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(login));

        using var assessment = await client.PostAsync($"/api/triage/{requestId}", content: null);
        Assert.Equal(HttpStatusCode.Created, assessment.StatusCode);
        using var assessmentBody = JsonDocument.Parse(await assessment.Content.ReadAsStringAsync());
        var assessmentId = assessmentBody.RootElement.GetProperty("id").GetInt32();
        using var approval = await client.PostAsJsonAsync($"/api/triage/{assessmentId}/reviews", new
        {
            action = "Approve",
            priority = (string?)null,
            note = "Synthetic stock validation."
        });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);

        using var zero = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 0,
            note = "Zero allocation must fail."
        });
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);

        using var oversize = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 5,
            note = "The available stock is only 4."
        });
        Assert.Equal(HttpStatusCode.Conflict, oversize.StatusCode);

        await using var verifyScope = app.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var remainingInventory = await verifyDb.ResourceInventories
            .SingleAsync(row => row.Id == inventoryId);
        Assert.Equal(4m, remainingInventory.QuantityAvailable);
        Assert.Empty(await verifyDb.ResourceAllocations.ToListAsync());
    }

    [Fact]
    public async Task Allocation_cancellation_restores_stock_once_and_repeat_is_noop()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, inventoryId, _) = await SeedShelterScenarioAsync(app);

        await PromoteToCoordinatorAsync(app, RecoveryApplication.ExistingEmail);
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(login));

        using var assessment = await client.PostAsync($"/api/triage/{requestId}", content: null);
        Assert.Equal(HttpStatusCode.Created, assessment.StatusCode);
        using var assessmentBody = JsonDocument.Parse(await assessment.Content.ReadAsStringAsync());
        var assessmentId = assessmentBody.RootElement.GetProperty("id").GetInt32();
        using var approval = await client.PostAsJsonAsync($"/api/triage/{assessmentId}/reviews", new
        {
            action = "Approve",
            priority = (string?)null,
            note = "Synthetic cancellation test."
        });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);

        using var allocation = await client.PostAsJsonAsync("/api/resource-allocations", new
        {
            emergencyRequestId = requestId,
            resourceInventoryId = inventoryId,
            quantity = 3,
            note = "Allocate three for cancellation."
        });
        Assert.Equal(HttpStatusCode.Created, allocation.StatusCode);
        using var allocationBody = JsonDocument.Parse(await allocation.Content.ReadAsStringAsync());
        var allocationId = allocationBody.RootElement.GetProperty("id").GetInt32();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var inventory = await db.ResourceInventories.SingleAsync(row => row.Id == inventoryId);
            Assert.Equal(9m, inventory.QuantityAvailable);
        }

        using var cancel = await client.PutAsJsonAsync($"/api/resource-allocations/{allocationId}/status",
            new { status = "Cancelled" });
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var inventory = await db.ResourceInventories.SingleAsync(row => row.Id == inventoryId);
            Assert.Equal(12m, inventory.QuantityAvailable);
        }

        using var repeatedCancel = await client.PutAsJsonAsync($"/api/resource-allocations/{allocationId}/status",
            new { status = "Cancelled" });
        Assert.Equal(HttpStatusCode.NoContent, repeatedCancel.StatusCode);

        await using var verifyScope = app.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var remainingInventory = await verifyDb.ResourceInventories.SingleAsync(row => row.Id == inventoryId);
        Assert.Equal(12m, remainingInventory.QuantityAvailable);
        Assert.Equal("Cancelled",
            (await verifyDb.ResourceAllocations.SingleAsync(row => row.Id == allocationId)).Status);
    }

    [Fact]
    public async Task Duplicate_detection_does_not_require_identical_requested_quantity_or_unit()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var (requestId, _, _) = await SeedShelterScenarioAsync(app);
        await PromoteToCoordinatorAsync(app, RecoveryApplication.ExistingEmail);
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(login));

        int duplicateId;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var original = await db.EmergencyRequests.FindAsync(requestId)
                ?? throw new InvalidOperationException("Synthetic test request was not created.");
            var duplicate = new EmergencyRequest
            {
                Version = new byte[8],
                CrisisReportId = original.CrisisReportId,
                RequesterUserId = original.RequesterUserId,
                RequestType = original.RequestType,
                Description = "Wheelchair access and medical support are urgently needed.",
                QuantityRequested = 12,
                UnitOfMeasure = "families",
                Priority = "High",
                Status = "Pending",
                RequestedAt = original.RequestedAt.AddMinutes(-1)
            };
            db.EmergencyRequests.Add(duplicate);
            await db.SaveChangesAsync();
            duplicateId = duplicate.Id;
        }

        using var response = await client.GetAsync($"/api/triage/{requestId}/possible-duplicates");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var candidates = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(candidates.EnumerateArray(), row => row.GetProperty("id").GetInt32() == duplicateId);
    }

    private static async Task<(int RequestId, int InventoryId, string UserId)> SeedShelterScenarioAsync(
        RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = new CrisisReport
        {
            Title = "Synthetic flooding exercise",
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
            RequestType = "Shelter",
            Description = "Wheelchair access and medical support are needed.",
            QuantityRequested = 5,
            UnitOfMeasure = "people",
            Priority = "Medium",
            Status = "Pending",
            RequestedAt = DateTime.UtcNow
        };
        var resourceType = new ResourceType
        {
            Code = "SHELTER",
            NameEnglish = "Emergency shelter kit",
            NameSinhala = "හදිසි නවාතැන් කට්ටලය",
            NameTamil = "அவசர தங்குமிடப் பெட்டி",
            UnitOfMeasure = "people",
            IsActive = true
        };
        var inventory = new ResourceInventory
        {
            ResourceType = resourceType,
            QuantityAvailable = 12,
            StorageLocation = "North District depot",
            LastUpdatedAt = DateTime.UtcNow
        };
        db.CrisisReports.Add(report);
        db.EmergencyRequests.Add(request);
        db.ResourceInventories.Add(inventory);
        db.Shelters.Add(new Shelter
        {
            Name = "Local shelter",
            District = "North District",
            Address = "Synthetic test location",
            Accessibility = "Wheelchair access and medical support",
            Capacity = 10,
            Occupied = 2
        });
        db.VolunteerProfiles.Add(new VolunteerProfile
        {
            UserId = user.Id,
            Skills = "Shelter logistics and construction",
            District = "North District",
            Available = true,
            Verified = true
        });
        var busyVolunteer = new ApplicationUser
        {
            UserName = "busy@example.invalid",
            Email = "busy@example.invalid",
            FullName = "Busy synthetic volunteer"
        };
        var created = await users.CreateAsync(busyVolunteer, "BusyVolunteer9!");
        Assert.True(created.Succeeded);
        var busyProfile = new VolunteerProfile
        {
            UserId = busyVolunteer.Id,
            Skills = "Shelter logistics",
            District = "North District",
            Available = true,
            Verified = true
        };
        db.VolunteerProfiles.Add(busyProfile);
        db.VolunteerAssignments.Add(new VolunteerAssignment
        {
            VolunteerProfile = busyProfile,
            EmergencyRequest = request,
            Task = "Active synthetic assignment",
            AssignedBy = user.Id,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return (request.Id, inventory.Id, user.Id);
    }

    private static async Task PromoteToCoordinatorAsync(RecoveryApplication app, string email)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var result = await users.AddToRoleAsync(user, "Coordinator");
        Assert.True(result.Succeeded);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email = RecoveryApplication.ExistingEmail, password });

    private static async Task<string> TokenAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Synthetic login did not return a token.");
    }
}
