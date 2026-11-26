using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

/// <summary>Road-distance, travel-time, urgency and suitability aware stock recommendations, and resilient batched routing.</summary>
public sealed class DistanceAwareRecommendationTests
{
    private static readonly OperationalRecommendationEngine.LocationContext NoArea = new(null, null, null, null, null, null, null, null, null);
    private static readonly OperationalRecommendationEngine.LocationCoverage NoCoverage = new(null, null, null, null, null, null, null, null);

    private static OperationalRecommendationEngine.ResourceCandidate Food(int id, decimal quantity, string location = "Depot") =>
        new(id, "FOOD", "Food packs", "ආහාර", "உணவு", "packs", quantity, location, NoCoverage);

    private static RouteEstimate Road(double km, double minutes) => new(km, minutes, "OSRM", "Road route");

    [Fact]
    public void Urgent_requests_prefer_nearer_stock_while_low_priority_requests_prefer_fuller_coverage()
    {
        // A: near but covers half. B: covers everything but is three hours away.
        var candidates = new[] { Food(1, 5), Food(2, 100) };
        var routes = new Dictionary<int, RouteEstimate> { [1] = Road(8, 15), [2] = Road(160, 180) };

        var critical = OperationalRecommendationEngine.MatchResources("Food", "packs", 10, NoArea, candidates, "Critical", "", routes);
        Assert.Equal(1, critical[0].Id);
        Assert.Equal("Recommended", critical[0].Role);
        Assert.Equal("Alternative", critical[1].Role);
        Assert.Equal((8d, 15d, "OSRM"), (critical[0].DistanceKm!.Value, critical[0].TravelMinutes!.Value, critical[0].DistanceSource));
        Assert.Contains(critical[0].Reasons, reason => reason.Contains("Road distance 8 km, about 15 min", StringComparison.Ordinal));
        Assert.Contains(critical[0].Reasons, reason => reason.Contains("Critical priority: travel time weighs 45", StringComparison.Ordinal));

        var low = OperationalRecommendationEngine.MatchResources("Food", "packs", 10, NoArea, candidates, "Low", "", routes);
        Assert.Equal(2, low[0].Id);
    }

    [Fact]
    public void Straight_line_fallbacks_are_scored_with_a_labelled_estimate_and_missing_coordinates_use_areas()
    {
        var routes = new Dictionary<int, RouteEstimate>
        {
            [1] = OsrmRoutingService.StraightLine(6.9271, 79.8612, 7.2906, 80.6337),
        };
        var matches = OperationalRecommendationEngine.MatchResources("Food", "packs", 5, NoArea, [Food(1, 5), Food(2, 5)], "High", "", routes);
        var estimated = Assert.Single(matches, row => row.Id == 1);
        Assert.True(estimated.TravelTimeEstimated);
        Assert.Equal("StraightLine", estimated.DistanceSource);
        // 94 km straight line x 1.4 road factor at 35 km/h is about 226 minutes.
        Assert.InRange(estimated.TravelMinutes!.Value, 215, 235);
        Assert.Contains(estimated.Reasons, reason => reason.Contains("estimate only", StringComparison.Ordinal));
        var unknown = Assert.Single(matches, row => row.Id == 2);
        Assert.Equal("NotCalculated", unknown.DistanceSource);
        Assert.Contains(unknown.Reasons, reason => reason.Contains("no map coordinates", StringComparison.Ordinal));
    }

    [Fact]
    public void Accessibility_needs_in_the_request_are_checked_against_the_stock_record()
    {
        var candidates = new[]
        {
            new OperationalRecommendationEngine.ResourceCandidate(1, "ACCESS", "Wheelchairs", "රෝද පුටු", "சக்கர நாற்காலி", "units", 4, "Central depot", NoCoverage),
            new OperationalRecommendationEngine.ResourceCandidate(2, "ACCESS", "Mobility aid kits", "ආබාධ", "மாற்றுத்திறன்", "units", 4, "Central depot", NoCoverage),
        };
        var matches = OperationalRecommendationEngine.MatchResources("Accessibility", "units", 2, NoArea, candidates, "High",
            "Elderly man needs a wheelchair after the flood");
        Assert.Equal(1, matches[0].Id);
        Assert.Contains(matches[0].Reasons, reason => reason.Contains("Stock record mentions: wheelchair access", StringComparison.Ordinal));
        Assert.Contains(matches[1].Reasons, reason => reason.Contains("unconfirmed for: wheelchair access", StringComparison.Ordinal));
    }

    [Fact]
    public void The_advisory_plan_splits_across_ranked_sources_and_reports_any_remaining_need()
    {
        var routes = new Dictionary<int, RouteEstimate> { [1] = Road(5, 10), [2] = Road(40, 55), [3] = Road(90, 120) };
        var ranked = OperationalRecommendationEngine.MatchResources("Food", "packs", 12, NoArea, [Food(1, 5), Food(2, 4), Food(3, 2)], "Critical", "", routes);
        var plan = OperationalRecommendationEngine.PlanAllocation(ranked, 12);
        Assert.True(plan.HumanApprovalRequired);
        Assert.Equal(11, plan.QuantityCovered);
        Assert.Equal(1, plan.QuantityUncovered);
        Assert.Equal(3, plan.Steps.Count);
        Assert.Equal(120, plan.SlowestTravelMinutes);
        Assert.Contains("supply request", plan.Summary, StringComparison.Ordinal);

        var single = OperationalRecommendationEngine.PlanAllocation(
            OperationalRecommendationEngine.MatchResources("Food", "packs", 3, NoArea, [Food(1, 5)], "Medium", "", routes), 3);
        Assert.Equal("One source can cover the whole remaining need.", single.Summary);
        Assert.Empty(OperationalRecommendationEngine.PlanAllocation([], 3).Steps);
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static OsrmRoutingService Service(HttpMessageHandler handler) =>
        new(new Factory(handler), new MemoryCache(new MemoryCacheOptions()), Options.Create(new RoutingOptions()), NullLogger<OsrmRoutingService>.Instance);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Batched_routing_coarsens_the_origin_caches_pairs_and_labels_unreachable_destinations()
    {
        var handler = new RecordingHandler(_ => Json("""{"code":"Ok","distances":[[12345.6,null]],"durations":[[1500,null]]}"""));
        var service = Service(handler);
        var origin = new GeoPoint(6.927149, 79.861244);
        GeoPoint[] destinations = [new(7.2906, 80.6337), new(9.6615, 80.0255)];

        var first = await service.RoutesFromAsync(origin, destinations, CancellationToken.None);
        Assert.Equal((12.3, 25d, "OSRM"), (first[0].DistanceKm, first[0].DurationMinutes, first[0].Source));
        Assert.Equal("NoRoadRoute", first[1].Source);
        Assert.Null(first[1].DurationMinutes);

        var url = Assert.Single(handler.Requests).ToString();
        Assert.Contains("/table/v1/driving/79.861000,6.927000;", url, StringComparison.Ordinal);
        Assert.DoesNotContain("6.927149", url, StringComparison.Ordinal);

        // The routed pair is cached; only the unanswered destination is asked again.
        await service.RoutesFromAsync(origin, [destinations[0]], CancellationToken.None);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_routing_failure_falls_back_to_labelled_estimates_and_pauses_further_calls()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = Service(handler);
        var origin = new GeoPoint(6.9271, 79.8612);

        var results = await service.RoutesFromAsync(origin, [new GeoPoint(7.2906, 80.6337)], CancellationToken.None);
        Assert.Equal("StraightLine", Assert.Single(results).Source);
        Assert.Single(handler.Requests);

        // The circuit breaker keeps the next requests local instead of waiting on a failing service.
        await service.RoutesFromAsync(origin, [new GeoPoint(8.3114, 80.4037)], CancellationToken.None);
        var single = await service.RouteAsync(6.9271, 79.8612, 7.2906, 80.6337, CancellationToken.None);
        Assert.Equal("StraightLine", single.Source);
        Assert.Single(handler.Requests);

        var timeout = new RecordingHandler(_ => throw new TaskCanceledException("timed out"));
        var slow = Service(timeout);
        Assert.Equal("StraightLine", Assert.Single(await slow.RoutesFromAsync(origin, [new GeoPoint(7.2906, 80.6337)], CancellationToken.None)).Source);
    }

    /// <summary>Deterministic routing for API tests: minutes equal to kilometres times two, no network.</summary>
    private sealed class FakeRouting : IRoutingService
    {
        public int Calls { get; private set; }
        public Task<RouteEstimate> RouteAsync(double fromLat, double fromLon, double toLat, double toLon, CancellationToken cancellationToken) =>
            Task.FromResult(Estimate(fromLat, fromLon, new GeoPoint(toLat, toLon)));

        public Task<IReadOnlyList<RouteEstimate>> RoutesFromAsync(GeoPoint origin, IReadOnlyList<GeoPoint> destinations, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<RouteEstimate>>(destinations.Select(to => Estimate(origin.Latitude, origin.Longitude, to)).ToArray());
        }

        private static RouteEstimate Estimate(double lat, double lon, GeoPoint to)
        {
            var km = OsrmRoutingService.StraightLine(lat, lon, to.Latitude, to.Longitude).DistanceKm * 1.2;
            return new RouteEstimate(Math.Round(km, 1), Math.Round(km * 2), "OSRM", "Synthetic road route");
        }
    }

    [Fact]
    public async Task Logistics_staff_get_ranked_distance_aware_alternatives_and_a_plan_that_reserves_nothing()
    {
        var fake = new FakeRouting();
        using var app = new RecoveryApplication(configureServices: services =>
        {
            services.RemoveAll<IRoutingService>();
            services.AddSingleton<IRoutingService>(fake);
        });
        using var client = app.Client();
        var tokens = new Dictionary<string, AuthenticationHeaderValue>();
        foreach (var (key, role) in new[] { ("logistics", AppRoles.LogisticsManager), ("case", AppRoles.CaseManager), ("citizen", (string?)null) })
        {
            await using (var scope = app.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = new ApplicationUser { UserName = $"{key}@example.invalid", Email = $"{key}@example.invalid", FullName = key };
                Assert.True((await users.CreateAsync(user, "Distance7!")).Succeeded);
                if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            }
            using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = $"{key}@example.invalid", password = "Distance7!" });
            using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            tokens[key] = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }

        async Task<(HttpStatusCode Status, JsonElement Body)> Send(HttpMethod method, string path, string key, object? body = null)
        {
            using var message = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
            message.Headers.Authorization = tokens[key];
            using var response = await client.SendAsync(message);
            var text = await response.Content.ReadAsStringAsync();
            return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
        }

        var crisis = (await Send(HttpMethod.Post, "/api/crisis-reports", "case", new
        {
            title = "Synthetic flood", description = "Distance test", location = "Colombo", crisisType = "Flood", severity = "High", affectedPeople = 10,
        })).Body.GetProperty("id").GetInt32();
        var created = await Send(HttpMethod.Post, "/api/emergency-requests", "citizen", new
        {
            crisisReportId = crisis, requestType = "Food", description = "Food for a family of six", quantityRequested = 10,
            unitOfMeasure = "packs", priority = "Critical", latitude = 6.9271, longitude = 79.8612,
        });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        var requestId = created.Body.GetProperty("id").GetInt32();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var food = new ResourceType { Code = "FOOD", NameEnglish = "Food packs", NameSinhala = "ආහාර", NameTamil = "உணவு", UnitOfMeasure = "packs" };
            db.ResourceInventories.AddRange(
                new ResourceInventory { ResourceType = food, QuantityAvailable = 6, StorageLocation = "Colombo depot", Latitude = 6.93, Longitude = 79.87 },
                new ResourceInventory { ResourceType = food, QuantityAvailable = 50, StorageLocation = "Jaffna depot", Latitude = 9.66, Longitude = 80.02 },
                new ResourceInventory { ResourceType = food, QuantityAvailable = 8, StorageLocation = "Unmapped store" });
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/resource-allocations/recommendations/{requestId}", "citizen")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/resource-allocations/recommendations/{requestId}", "case")).Status);

        var (status, result) = await Send(HttpMethod.Get, $"/api/resource-allocations/recommendations/{requestId}", "logistics");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(result.GetProperty("humanApprovalRequired").GetBoolean());
        Assert.Contains("must approve", result.GetProperty("approvalNote").GetString(), StringComparison.Ordinal);
        Assert.Equal("OSRM", result.GetProperty("routing").GetProperty("source").GetString());
        Assert.Equal(2, result.GetProperty("routing").GetProperty("routedDestinations").GetInt32());
        Assert.Equal(1, fake.Calls);

        var resources = result.GetProperty("resources").EnumerateArray().ToArray();
        Assert.Equal(3, resources.Length);
        Assert.Equal("Colombo depot", resources[0].GetProperty("storageLocation").GetString());
        Assert.Equal("Recommended", resources[0].GetProperty("role").GetString());
        Assert.Contains(resources, row => row.GetProperty("storageLocation").GetString() == "Unmapped store"
            && row.GetProperty("distanceSource").GetString() == "NotCalculated");
        var plan = result.GetProperty("plan");
        Assert.Equal(10m, plan.GetProperty("quantityCovered").GetDecimal());
        Assert.Equal(0m, plan.GetProperty("quantityUncovered").GetDecimal());
        Assert.Equal(2, plan.GetProperty("steps").GetArrayLength());

        // The case manager's triage view shows the same distance-aware ranking.
        var triage = await Send(HttpMethod.Get, $"/api/triage/{requestId}/recommendations", "case");
        Assert.Equal(HttpStatusCode.OK, triage.Status);
        Assert.Equal("Colombo depot", triage.Body.GetProperty("resources")[0].GetProperty("storageLocation").GetString());
        Assert.True(triage.Body.TryGetProperty("resourcePlan", out _));

        // Advisory only: no stock was reserved and quantities are unchanged.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(0, await db.ResourceAllocations.CountAsync());
            Assert.Equal(64m, await db.ResourceInventories.SumAsync(row => row.QuantityAvailable));
        }
    }
}
