using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

/// <summary>
/// Account deactivation and the administrative audit trail, idempotent offline submission,
/// case reopening, crisis operational areas and lifecycle, and the isolated shortage simulation.
/// </summary>
public sealed class FinalCompletionTests
{
    private const string Password = "FinalFlow7!";

    private sealed class Scenario : IDisposable
    {
        public RecoveryApplication App { get; } = new();
        public HttpClient Client { get; }
        public Dictionary<string, AuthenticationHeaderValue> Tokens { get; } = [];

        public Scenario() => Client = App.Client();

        public static string Email(string key) => $"{key}@example.invalid";

        public async Task CreateAsync(string key, string? role)
        {
            await using var scope = App.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = Email(key), Email = Email(key), FullName = $"Synthetic {key}" };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }

        public async Task<HttpResponseMessage> LoginAsync(string key) =>
            await Client.PostAsJsonAsync("/api/auth/login", new { email = Email(key), password = Password });

        public async Task UserAsync(string key, string? role)
        {
            await CreateAsync(key, role);
            using var login = await LoginAsync(key);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            Tokens[key] = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string key, object? body = null)
        {
            var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Authorization = Tokens[key];
            return await Client.SendAsync(request);
        }

        public async Task<JsonElement> JsonAsync(HttpMethod method, string path, string key, object? body = null,
            HttpStatusCode expected = HttpStatusCode.OK)
        {
            using var response = await SendAsync(method, path, key, body);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{method} {path} as {key}: {(int)response.StatusCode} {text}");
            return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        }

        public async Task<int> CrisisAsync(string key, object? area = null)
        {
            var body = new Dictionary<string, object?>
            {
                ["title"] = "Synthetic landslide", ["description"] = "Final completion scenario", ["location"] = "Kandy",
                ["crisisType"] = "Landslide", ["severity"] = "High", ["affectedPeople"] = 40,
            };
            if (area is not null)
                foreach (var property in area.GetType().GetProperties()) body[property.Name] = property.GetValue(area);
            return (await JsonAsync(HttpMethod.Post, "/api/crisis-reports", key, body, HttpStatusCode.Created))
                .GetProperty("id").GetInt32();
        }

        public object RequestBody(int crisisId, Guid? clientRequestId = null, decimal quantity = 3) => new
        {
            crisisReportId = crisisId, requestType = "Food", description = "Synthetic food need for completion tests",
            quantityRequested = quantity, unitOfMeasure = "packs", priority = "High", clientRequestId,
        };

        public async Task WithDbAsync(Func<ApplicationDbContext, Task> action)
        {
            await using var scope = App.Services.CreateAsyncScope();
            await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        }

        public void Dispose()
        {
            Client.Dispose();
            App.Dispose();
        }
    }

    [Fact]
    public async Task Deactivation_blocks_sign_in_and_sessions_and_every_account_action_is_audited()
    {
        using var s = new Scenario();
        await s.UserAsync("admin", AppRoles.Admin);
        await s.UserAsync("citizen", null);
        await s.CreateAsync("second-admin", AppRoles.Admin);

        await s.JsonAsync(HttpMethod.Post, "/api/staff-roles", "admin",
            new { email = Scenario.Email("citizen"), role = AppRoles.Volunteer }, HttpStatusCode.NoContent);
        await s.JsonAsync(HttpMethod.Delete, "/api/staff-roles", "admin",
            new { email = Scenario.Email("citizen"), role = AppRoles.Volunteer }, HttpStatusCode.NoContent);
        // Revoking rotated the stamp, so sign in again for a current session.
        using (var again = await s.LoginAsync("citizen"))
        {
            using var body = JsonDocument.Parse(await again.Content.ReadAsStringAsync());
            s.Tokens["citizen"] = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }
        await s.JsonAsync(HttpMethod.Get, "/api/account/profile", "citizen");

        await s.JsonAsync(HttpMethod.Post, "/api/staff-roles/deactivate", "admin",
            new { email = Scenario.Email("citizen"), reason = "Duplicate account" }, HttpStatusCode.NoContent);

        // The existing session ends immediately and sign-in is refused after the password is proven.
        using (var profile = await s.SendAsync(HttpMethod.Get, "/api/account/profile", "citizen"))
            Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
        using (var login = await s.LoginAsync("citizen"))
            Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);

        // Administrators, including the caller, cannot be suspended here.
        await s.JsonAsync(HttpMethod.Post, "/api/staff-roles/deactivate", "admin",
            new { email = Scenario.Email("admin"), reason = (string?)null }, HttpStatusCode.Conflict);
        await s.JsonAsync(HttpMethod.Post, "/api/staff-roles/deactivate", "admin",
            new { email = Scenario.Email("second-admin"), reason = (string?)null }, HttpStatusCode.Conflict);

        await s.JsonAsync(HttpMethod.Post, "/api/staff-roles/reactivate", "admin",
            new { email = Scenario.Email("citizen"), reason = "Confirmed genuine" }, HttpStatusCode.NoContent);
        using (var login = await s.LoginAsync("citizen"))
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var audit = await s.JsonAsync(HttpMethod.Get, "/api/staff-roles/audit", "admin");
        var actions = audit.EnumerateArray().Select(row => row.GetProperty("action").GetString() ?? "").Reverse().ToArray();
        Assert.Equal(["RoleGranted", "RoleRevoked", "AccountDeactivated", "AccountReactivated"], actions);
        Assert.All(audit.EnumerateArray(), row =>
        {
            Assert.Equal(Scenario.Email("admin"), row.GetProperty("actor").GetString());
            Assert.Equal(Scenario.Email("citizen"), row.GetProperty("subject").GetString());
        });
        Assert.Contains(audit.EnumerateArray(), row => row.GetProperty("detail").GetString() == "Duplicate account");

        var accounts = await s.JsonAsync(HttpMethod.Get, $"/api/staff-roles?search={Uri.EscapeDataString("citizen")}", "admin");
        Assert.Equal(JsonValueKind.Null, accounts[0].GetProperty("deactivatedAt").ValueKind);
    }

    [Fact]
    public async Task Citizens_cannot_read_the_audit_trail_or_suspend_accounts()
    {
        using var s = new Scenario();
        await s.UserAsync("citizen", null);
        await s.CreateAsync("other", null);
        using var audit = await s.SendAsync(HttpMethod.Get, "/api/staff-roles/audit", "citizen");
        Assert.Equal(HttpStatusCode.Forbidden, audit.StatusCode);
        using var deactivate = await s.SendAsync(HttpMethod.Post, "/api/staff-roles/deactivate", "citizen",
            new { email = Scenario.Email("other") });
        Assert.Equal(HttpStatusCode.Forbidden, deactivate.StatusCode);
    }

    [Fact]
    public async Task Offline_resubmission_with_the_same_device_id_returns_the_original_request()
    {
        using var s = new Scenario();
        await s.UserAsync("case", AppRoles.CaseManager);
        await s.UserAsync("citizen", null);
        await s.UserAsync("neighbour", null);
        var crisis = await s.CrisisAsync("case");
        var clientId = Guid.NewGuid();

        var first = await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, clientId), HttpStatusCode.Created);
        var replay = await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, clientId), HttpStatusCode.OK);
        Assert.Equal(first.GetProperty("id").GetInt32(), replay.GetProperty("id").GetInt32());

        // Identifiers are scoped to the requester, so another person's draft is never matched.
        var other = await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "neighbour", s.RequestBody(crisis, clientId), HttpStatusCode.Created);
        Assert.NotEqual(first.GetProperty("id").GetInt32(), other.GetProperty("id").GetInt32());

        // Copies of one draft sent at the same moment still create a single request.
        var racing = Guid.NewGuid();
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            s.SendAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, racing))));
        var ids = new HashSet<int>();
        foreach (var response in responses)
        {
            Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, $"{response.StatusCode}");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            ids.Add(body.RootElement.GetProperty("id").GetInt32());
            response.Dispose();
        }
        Assert.Single(ids);

        await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, Guid.Empty), HttpStatusCode.BadRequest);
        await s.WithDbAsync(async db => Assert.Equal(3, await db.EmergencyRequests.CountAsync()));
    }

    [Fact]
    public async Task Case_staff_can_reopen_closed_requests_with_a_recorded_reason_but_merged_duplicates_stay_closed()
    {
        using var s = new Scenario();
        await s.UserAsync("case", AppRoles.CaseManager);
        await s.UserAsync("citizen", null);
        var crisis = await s.CrisisAsync("case");
        var fulfilled = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        var cancelled = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        var open = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        var duplicate = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/merge", "case", new { intoRequestId = open });
        await s.WithDbAsync(async db =>
        {
            await db.EmergencyRequests.Where(row => row.Id == fulfilled).ExecuteUpdateAsync(row => row.SetProperty(r => r.Status, "Fulfilled"));
            await db.EmergencyRequests.Where(row => row.Id == cancelled).ExecuteUpdateAsync(row => row.SetProperty(r => r.Status, "Cancelled"));
        });

        var reason = new { reason = "Family reports the delivered food was spoiled" };
        using (var denied = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{fulfilled}/reopen", "citizen", reason))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("InProgress", (await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{fulfilled}/reopen", "case", reason)).GetProperty("status").GetString());
        Assert.Equal("Pending", (await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{cancelled}/reopen", "case", reason)).GetProperty("status").GetString());
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{open}/reopen", "case", reason, HttpStatusCode.Conflict);
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/reopen", "case", reason, HttpStatusCode.Conflict);
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{cancelled}/reopen", "case", new { reason = "no" }, HttpStatusCode.BadRequest);

        var timeline = await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{fulfilled}/history", "citizen");
        var reopened = Assert.Single(timeline.EnumerateArray(), row => row.GetProperty("action").GetString() == "Reopened");
        Assert.Equal(reason.reason, reopened.GetProperty("note").GetString());
        Assert.Contains(timeline.EnumerateArray(), row => row.GetProperty("action").GetString() == "StatusChanged"
            && row.GetProperty("fromValue").GetString() == "Fulfilled" && row.GetProperty("toValue").GetString() == "InProgress");
        // The notice is committed to the outbox with the reopening and delivered asynchronously.
        await s.WithDbAsync(async db => Assert.Equal(2, (await db.OutboxEvents.Where(row => row.EmergencyRequestId == fulfilled
            || row.EmergencyRequestId == cancelled).Select(row => row.PayloadJson).ToListAsync())
            .Count(payload => payload.Contains("reopened your assistance request"))));
    }

    [Fact]
    public async Task Crisis_events_record_their_operational_area_and_close_only_when_no_requests_are_open()
    {
        using var s = new Scenario();
        await s.UserAsync("case", AppRoles.CaseManager);
        await s.UserAsync("citizen", null);
        int central = 0, kandy = 0, western = 0;
        await s.WithDbAsync(async db =>
        {
            var centralProvince = new Province { Code = "LK-2", NameEnglish = "Central" };
            var westernProvince = new Province { Code = "LK-1", NameEnglish = "Western" };
            var kandyDistrict = new District { Code = "LK-21", NameEnglish = "Kandy", Province = centralProvince };
            db.AddRange(centralProvince, westernProvince, kandyDistrict);
            await db.SaveChangesAsync();
            (central, kandy, western) = (centralProvince.Id, kandyDistrict.Id, westernProvince.Id);
        });

        var crisis = await s.CrisisAsync("case", new { districtId = kandy });
        var report = await s.JsonAsync(HttpMethod.Get, $"/api/crisis-reports/{crisis}", "case");
        Assert.Equal(central, report.GetProperty("provinceId").GetInt32());
        Assert.Equal("Kandy", report.GetProperty("districtName").GetString());
        Assert.Equal("Central", report.GetProperty("provinceName").GetString());

        using (var mismatch = await s.SendAsync(HttpMethod.Post, "/api/crisis-reports", "case", new
        {
            title = "Mismatched area", description = "District outside province", location = "Kandy",
            crisisType = "Flood", severity = "Low", affectedPeople = 1, provinceId = western, districtId = kandy,
        }))
            Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        var request = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        using (var denied = await s.SendAsync(HttpMethod.Put, $"/api/crisis-reports/{crisis}/status", "citizen", new { status = "Active" }))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("Active", (await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{crisis}/status", "case", new { status = "Active" })).GetProperty("status").GetString());
        await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{crisis}/status", "case", new { status = "Closed" }, HttpStatusCode.Conflict);
        await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{crisis}/status", "case", new { status = "Finished" }, HttpStatusCode.BadRequest);

        await s.WithDbAsync(db => db.EmergencyRequests.Where(row => row.Id == request)
            .ExecuteUpdateAsync(row => row.SetProperty(r => r.Status, "Fulfilled")));
        Assert.Equal("Closed", (await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{crisis}/status", "case", new { status = "Closed" })).GetProperty("status").GetString());
        await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Shortage_simulation_changes_only_an_in_memory_copy_of_stock_and_demand()
    {
        using var s = new Scenario();
        await s.UserAsync("case", AppRoles.CaseManager);
        await s.UserAsync("logistics", AppRoles.LogisticsManager);
        await s.UserAsync("citizen", null);
        var crisis = await s.CrisisAsync("case");
        await s.WithDbAsync(async db =>
        {
            var food = new ResourceType { Code = "FOOD", NameEnglish = "Food packs", NameSinhala = "ආහාර", NameTamil = "உணவு", UnitOfMeasure = "packs" };
            db.ResourceInventories.Add(new ResourceInventory { ResourceType = food, QuantityAvailable = 4, StorageLocation = "Synthetic depot" });
            await db.SaveChangesAsync();
        });
        await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, quantity: 3), HttpStatusCode.Created);
        await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", s.RequestBody(crisis, quantity: 3), HttpStatusCode.Created);

        var current = await s.JsonAsync(HttpMethod.Get, "/api/shortages", "logistics");
        Assert.Equal(2m, Assert.Single(current.GetProperty("groups").EnumerateArray()).GetProperty("shortfall").GetDecimal());

        var restocked = await s.JsonAsync(HttpMethod.Post, "/api/shortages/simulation", "logistics", new
        {
            stockChanges = new[] { new { resourceTypeCode = "FOOD", percentChange = 100m } },
        });
        Assert.True(restocked.GetProperty("isSimulation").GetBoolean());
        Assert.Equal(2m, restocked.GetProperty("baseline").GetProperty("totalShortfall").GetDecimal());
        Assert.Equal(0, restocked.GetProperty("simulated").GetProperty("shortageGroups").GetInt32());

        var surge = await s.JsonAsync(HttpMethod.Post, "/api/shortages/simulation", "logistics", new
        {
            stockChanges = new[] { new { resourceTypeCode = "food", percentChange = -50m } },
            additionalDemand = new[] { new { requestType = "Food", unit = "packs", quantity = 5m, priority = "Critical" } },
        });
        var group = Assert.Single(surge.GetProperty("groups").EnumerateArray());
        Assert.Equal(2m, group.GetProperty("available").GetDecimal());
        Assert.Equal(9m, group.GetProperty("shortfall").GetDecimal());
        var first = group.GetProperty("requests")[0];
        Assert.True(first.GetProperty("requestId").GetInt32() < 0, "the hypothetical Critical request ranks first");

        using (var denied = await s.SendAsync(HttpMethod.Post, "/api/shortages/simulation", "citizen", new { }))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await s.JsonAsync(HttpMethod.Post, "/api/shortages/simulation", "logistics", new
        {
            stockChanges = new[] { new { resourceTypeCode = "FOOD", percentChange = -150m } },
        }, HttpStatusCode.BadRequest);

        await s.WithDbAsync(async db =>
        {
            Assert.Equal(4m, await db.ResourceInventories.Select(row => row.QuantityAvailable).SingleAsync());
            Assert.Equal(2, await db.EmergencyRequests.CountAsync());
            Assert.Equal(0, await db.ResourceAllocations.CountAsync());
        });
    }
}
