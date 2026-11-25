using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class OperationsAnalyticsApiTests
{
    [Fact]
    public async Task Analytics_are_staff_only_and_apply_date_and_report_status_filters()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        await SeedReportsAsync(app);

        using var anonymous = await client.GetAsync("/api/operations-analytics");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginTokenAsync(client));
        using var viewer = await client.GetAsync("/api/operations-analytics");
        Assert.Equal(HttpStatusCode.Forbidden, viewer.StatusCode);

        await PromoteToCoordinatorAsync(app);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await LoginTokenAsync(client));
        using var filtered = await client.GetAsync(
                    "/api/operations-analytics?from=2026-01-01&to=2026-01-31&provinceId=1&districtId=1&reportStatus=Pending");
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);

        using var body = JsonDocument.Parse(await filtered.Content.ReadAsStringAsync());
        var root = body.RootElement;
        Assert.Equal("2026-01-01", root.GetProperty("filters").GetProperty("from").GetString());
        Assert.Equal("2026-01-31", root.GetProperty("filters").GetProperty("to").GetString());
        Assert.Equal(1, root.GetProperty("filters").GetProperty("provinceId").GetInt32());
        Assert.Equal(1, root.GetProperty("filters").GetProperty("districtId").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("crisisReports").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("pendingReports").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("emergencyRequests").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("criticalOpenRequests").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("resourceTypesWithStock").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("resourceTypesWithShortages").GetInt32());
        Assert.Equal(6, root.GetProperty("kpis").GetProperty("availableShelterPlaces").GetInt64());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("volunteersAvailableNow").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("completedAssignments").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("activeCampaigns").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("pendingExpenditures").GetInt32());
        Assert.Equal(1, root.GetProperty("kpis").GetProperty("humanApprovedAiRecommendations").GetInt32());
        Assert.Equal(0, root.GetProperty("kpis").GetProperty("aiOverrides").GetInt32());
        Assert.Equal(0, root.GetProperty("kpis").GetProperty("aiOverrideRatePercent").GetDouble());
        Assert.Equal(0, root.GetProperty("kpis").GetProperty("averageResponseHours").GetDouble());
        var reportStatus = Assert.Single(root.GetProperty("reportsByStatus").EnumerateArray());
        Assert.Equal("Pending", reportStatus.GetProperty("label").GetString());
        Assert.Equal(1, reportStatus.GetProperty("count").GetInt32());
        var inventory = Assert.Single(root.GetProperty("inventoryByResource").EnumerateArray());
        Assert.Equal(7, inventory.GetProperty("shortageQuantity").GetDecimal());
        var district = Assert.Single(root.GetProperty("requestsByDistrict").EnumerateArray());
        Assert.Equal("Colombo", district.GetProperty("district").GetString());
        var shelter = Assert.Single(root.GetProperty("sheltersByDistrict").EnumerateArray());
        Assert.Equal(10, shelter.GetProperty("capacity").GetInt64());
        var campaign = Assert.Single(root.GetProperty("campaignProgress").EnumerateArray());
        Assert.Equal(50, campaign.GetProperty("percentComplete").GetDouble());
        var donation = Assert.Single(root.GetProperty("donationsByKindAndStatus").EnumerateArray());
        Assert.Equal("Monetary", donation.GetProperty("kind").GetString());
        var financialDonation = Assert.Single(root.GetProperty("financialDonationsByCurrency").EnumerateArray());
        Assert.Equal(2500, financialDonation.GetProperty("amount").GetDecimal());
        var expenditure = Assert.Single(root.GetProperty("expendituresByStatusAndCurrency").EnumerateArray());
        Assert.Equal(100, expenditure.GetProperty("amount").GetDecimal());
        var recommendation = Assert.Single(root.GetProperty("recommendationsByState").EnumerateArray());
        Assert.Equal("Approved", recommendation.GetProperty("label").GetString());
        Assert.Equal(1, recommendation.GetProperty("count").GetInt32());
        Assert.Single(root.GetProperty("recommendationReviewsByAction").EnumerateArray());

        using var reversedDates = await client.GetAsync(
            "/api/operations-analytics?from=2026-02-01&to=2026-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, reversedDates.StatusCode);
        using var longPeriod = await client.GetAsync(
            "/api/operations-analytics?from=2025-01-01&to=2026-01-02");
        Assert.Equal(HttpStatusCode.BadRequest, longPeriod.StatusCode);
        using var unknownProvince = await client.GetAsync(
            "/api/operations-analytics?provinceId=999");
        Assert.Equal(HttpStatusCode.BadRequest, unknownProvince.StatusCode);
    }

    private static async Task SeedReportsAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic analytics account was not created.");
        var province = new Province { Code = "T-1", NameEnglish = "Test Province" };
        var district = new District { Code = "T-11", NameEnglish = "Colombo", Province = province };
        var dsDivision = new DSDivision
        {
            Code = "T-DS",
            NameEnglish = "Test DS",
            NameSinhala = "පරීක්ෂණ",
            NameTamil = "சோதனை",
            District = district,
            IsOfficiallyVerified = true
        };
        var gnDivision = new GNDivision
        {
            Code = "T-GN",
            NameEnglish = "Test GN",
            NameSinhala = "පරීක්ෂණ",
            NameTamil = "சோதனை",
            DSDivision = dsDivision,
            IsOfficiallyVerified = true
        };
        var report = new CrisisReport
        {
            Title = "Synthetic pending report",
            Description = "Synthetic test data.",
            Location = "Test location",
            CrisisType = "Flood",
            Severity = "Critical",
            Status = "Pending",
            AffectedPeople = 12,
            ReportedAt = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        };
        var request = new EmergencyRequest
        {
            RequesterUserId = user.Id,
            Version = new byte[8],
            CrisisReport = report,
            RequestType = "Food",
            Description = "Synthetic assistance request.",
            QuantityRequested = 12,
            UnitOfMeasure = "kits",
            GNDivision = gnDivision,
            Priority = "Critical",
            Status = "Pending",
            RequestedAt = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        };
        db.CrisisReports.AddRange(
            report,
            new CrisisReport
            {
                Title = "Unlocated synthetic report",
                Description = "Synthetic test data.",
                Location = "Test location",
                CrisisType = "Fire",
                Severity = "Low",
                Status = "Pending",
                AffectedPeople = 2,
                ReportedAt = new DateTime(2026, 1, 16, 12, 0, 0, DateTimeKind.Utc)
            });
        db.EmergencyRequests.Add(request);
        db.ResourceInventories.Add(new ResourceInventory
        {
            ResourceType = new ResourceType
            {
                Code = "T-FOOD",
                NameEnglish = "Food",
                NameSinhala = "ආහාර",
                NameTamil = "உணவு",
                UnitOfMeasure = "kits",
                IsActive = true
            },
            QuantityAvailable = 5,
            StorageLocation = "Synthetic test depot",
            GNDivision = gnDivision,
            LastUpdatedAt = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)
        });
        db.Shelters.Add(new Shelter
        {
            Name = "Synthetic shelter",
            District = "Colombo",
            Address = "Synthetic test address",
            Accessibility = "Step-free access",
            Capacity = 10,
            Occupied = 4
        });
        var volunteer = new VolunteerProfile
        {
            UserId = user.Id,
            Skills = "Synthetic logistics",
            District = "Colombo",
            Available = true,
            Verified = true
        };
        db.VolunteerProfiles.Add(volunteer);
        db.VolunteerAssignments.Add(new VolunteerAssignment
        {
            VolunteerProfile = volunteer,
            EmergencyRequest = request,
            Task = "Synthetic completed task",
            AssignedBy = user.Id,
            AssignedAt = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            Status = "Completed",
            CompletedAt = new DateTimeOffset(2026, 1, 16, 12, 0, 0, TimeSpan.Zero)
        });
        var campaign = new DonationCampaign
        {
            Name = "Synthetic campaign",
            Description = "Synthetic campaign for analytics.",
            Kind = "Monetary",
            TargetAmount = 5000,
            TargetUnit = "LKR",
            StartsAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            EndsAt = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
            Status = "Active",
            CreatedBy = user.Id,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };
        var organization = new ReliefOrganization { Name = "Synthetic organization", District = "Colombo" };
        db.DonationCampaigns.Add(campaign);
        db.DonationRecords.Add(new DonationRecord
        {
            ReliefOrganization = organization,
            DonorName = "Synthetic donor",
            Kind = "Monetary",
            Description = "Synthetic received donation.",
            Quantity = 2500,
            Unit = "LKR",
            RecordedBy = user.Id,
            RecordedAt = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            EmergencyRequest = request,
            DonationCampaign = campaign,
            Status = "Received",
            IsFlagged = false
        });
        db.DonationExpenditures.Add(new DonationExpenditure
        {
            Campaign = campaign,
            EmergencyRequest = request,
            Amount = 100,
            Currency = "LKR",
            Description = "Synthetic pending expenditure.",
            Status = "PendingApproval",
            RecordedBy = user.Id,
            RecordedAt = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)
        });
        var recommendation = new TriageRecommendation
        {
            EmergencyRequest = request,
            Priority = "Critical",
            Score = 90,
            Confidence = "High",
            ReasonsJson = "[]",
            Method = "Rules",
            GeneratedBy = user.Id,
            CreatedAt = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            State = "Approved",
            Version = new byte[8]
        };
        db.TriageRecommendations.Add(recommendation);
        await db.SaveChangesAsync();
        db.Set<TriageReview>().Add(new TriageReview
        {
            TriageRecommendationId = recommendation.Id,
            Action = "Approve",
            Note = "Synthetic human review.",
            ActorId = user.Id,
            ReviewedAt = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)
        });
        await db.SaveChangesAsync();
    }

    private static async Task PromoteToCoordinatorAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic analytics account was not created.");
        var result = await users.AddToRoleAsync(user, "Coordinator");
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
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
}
