using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Distance-aware stock and shelter recommendations for one assistance request (advisory only).
/// Candidates are filtered by type, unit and availability, then ranked by road travel time,
/// quantity coverage, suitability and urgency. One batched routing request is made per
/// recommendation. When the routing service is slow or down, estimates are clearly labelled and
/// the ranking still works. Nothing is reserved: allocation always needs an authorised person.
/// </summary>
public sealed class ResourceRecommendationService(ApplicationDbContext db, IRoutingService routing, IOptions<RoutingOptions> routingOptions)
{
    internal sealed record RoutingSummary(bool Calculated, string Source, string Note, int RoutedDestinations);

    internal sealed record Recommendation(
        EmergencyRequest Request,
        OperationalRecommendationEngine.LocationContext Location,
        decimal QuantityRemaining,
        IReadOnlyList<OperationalRecommendationEngine.ResourceSuggestion> Resources,
        OperationalRecommendationEngine.AllocationPlan Plan,
        IReadOnlyList<OperationalRecommendationEngine.ShelterSuggestion> Shelters,
        RoutingSummary Routing);

    internal async Task<Recommendation?> RecommendAsync(int requestId, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking()
            .Include(row => row.CrisisReport)
            .Include(row => row.GNDivision)
                .ThenInclude(row => row!.DSDivision)
                    .ThenInclude(row => row.District)
            .SingleOrDefaultAsync(row => row.Id == requestId, ct);
        if (request is null) return null;

        var gn = request.GNDivision;
        var district = gn?.DSDivision.District;
        var location = new OperationalRecommendationEngine.LocationContext(
            gn?.Id, district?.Id, gn?.NameEnglish, gn?.NameSinhala, gn?.NameTamil,
            district?.NameEnglish, district?.NameSinhala, district?.NameTamil, request.CrisisReport.Location);

        var allocated = await db.ResourceAllocations.AsNoTracking()
            .Where(row => row.EmergencyRequestId == request.Id && row.Status != "Cancelled" && row.Status != "Rejected")
            .SumAsync(row => (decimal?)row.QuantityAllocated, ct) ?? 0m;
        var remaining = Math.Max(0, request.QuantityRequested - allocated);
        var unit = request.UnitOfMeasure.Trim().ToLower();
        var resources = await db.ResourceInventories.AsNoTracking()
            .Where(row => row.ResourceType.IsActive && row.QuantityAvailable > 0 && row.ResourceType.UnitOfMeasure.ToLower() == unit)
            .OrderByDescending(row => row.LastUpdatedAt)
            .Select(row => new
            {
                row.Id, row.ResourceType.Code, row.ResourceType.NameEnglish, row.ResourceType.NameSinhala,
                row.ResourceType.NameTamil, row.ResourceType.UnitOfMeasure, row.QuantityAvailable, row.StorageLocation,
                row.Latitude, row.Longitude,
                GnDivisionId = row.GNDivisionId,
                GnEnglish = row.GNDivision == null ? null : row.GNDivision.NameEnglish,
                GnSinhala = row.GNDivision == null ? null : row.GNDivision.NameSinhala,
                GnTamil = row.GNDivision == null ? null : row.GNDivision.NameTamil,
                DistrictId = row.GNDivision == null ? (int?)null : row.GNDivision.DSDivision.DistrictId,
                DistrictEnglish = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameEnglish,
                DistrictSinhala = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameSinhala,
                DistrictTamil = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameTamil,
            })
            .ToListAsync(ct);
        var typed = resources.Where(row => OperationalRecommendationEngine.MatchesResourceType(request.RequestType,
            row.Code, row.NameEnglish, row.NameSinhala, row.NameTamil)).ToList();

        var placed = await db.ShelterPlacements.AsNoTracking()
            .Where(row => row.EmergencyRequestId == request.Id && row.ReleasedAt == null)
            .SumAsync(row => (int?)row.People, ct) ?? 0;
        var isShelter = request.RequestType.Equals("Shelter", StringComparison.OrdinalIgnoreCase);
        var shelters = !isShelter ? [] : await db.Shelters.AsNoTracking()
            .Where(row => row.Capacity > row.Occupied)
            .OrderByDescending(row => row.Capacity - row.Occupied)
            .Select(row => new { row.Id, row.Name, row.District, row.Address, row.Accessibility, row.Capacity, row.Occupied, row.Latitude, row.Longitude })
            .ToListAsync(ct);

        // Routing: only candidates with coordinates, nearest first by straight line, one batched call.
        var resourceRoutes = new Dictionary<int, RouteEstimate>();
        var shelterRoutes = new Dictionary<int, RouteEstimate>();
        RoutingSummary summary;
        if (request.Latitude is not double lat || request.Longitude is not double lon)
        {
            summary = new RoutingSummary(false, "NotCalculated",
                "The request has no map location, so distance was not calculated; candidates are ranked by administrative area.", 0);
        }
        else
        {
            var origin = new GeoPoint(lat, lon);
            var targets = typed.Where(row => row.Latitude is not null && row.Longitude is not null)
                .Select(row => (Kind: 'r', row.Id, Point: new GeoPoint(row.Latitude!.Value, row.Longitude!.Value)))
                .Concat(shelters.Where(row => row.Latitude is not null && row.Longitude is not null)
                    .Select(row => (Kind: 's', row.Id, Point: new GeoPoint(row.Latitude!.Value, row.Longitude!.Value))))
                .OrderBy(row => OsrmRoutingService.StraightLine(lat, lon, row.Point.Latitude, row.Point.Longitude).DistanceKm)
                .ToList();
            var limit = Math.Max(1, routingOptions.Value.MaxTableDestinations);
            var routed = targets.Take(limit).ToList();
            var estimates = routed.Count == 0 ? [] : await routing.RoutesFromAsync(origin, routed.Select(row => row.Point).ToList(), ct);
            for (var index = 0; index < targets.Count; index++)
            {
                var target = targets[index];
                var estimate = index < routed.Count ? estimates[index]
                    : OsrmRoutingService.StraightLine(lat, lon, target.Point.Latitude, target.Point.Longitude);
                (target.Kind == 'r' ? resourceRoutes : shelterRoutes)[target.Id] = estimate;
            }
            var sources = estimates.Select(row => row.Source).Distinct().ToArray();
            summary = targets.Count == 0
                ? new RoutingSummary(false, "NotCalculated", "No matching stock or shelter has map coordinates; ranked by administrative area.", 0)
                : sources.SequenceEqual(["OSRM"])
                    ? new RoutingSummary(true, "OSRM", "Road distance and driving time from OpenStreetMap data (OSRM). Traffic, damage and closures are not included.", routed.Count)
                    : new RoutingSummary(true, sources.Contains("OSRM") ? "Mixed" : "StraightLine",
                        "The routing service was unavailable for some or all candidates: those distances are straight-line and travel times are estimates.", routed.Count);
        }

        var ranked = OperationalRecommendationEngine.MatchResources(
            request.RequestType, request.UnitOfMeasure, remaining, location,
            typed.Select(row => new OperationalRecommendationEngine.ResourceCandidate(
                row.Id, row.Code, row.NameEnglish, row.NameSinhala, row.NameTamil, row.UnitOfMeasure,
                row.QuantityAvailable, row.StorageLocation,
                new OperationalRecommendationEngine.LocationCoverage(row.GnDivisionId, row.DistrictId,
                    row.GnEnglish, row.GnSinhala, row.GnTamil, row.DistrictEnglish, row.DistrictSinhala, row.DistrictTamil))),
            request.Priority, request.Description, resourceRoutes);
        var shelterSuggestions = OperationalRecommendationEngine.MatchShelters(
            request.RequestType, request.Description, Math.Max(0, (int)Math.Floor(request.QuantityRequested - placed)), location,
            shelters.Select(row => new OperationalRecommendationEngine.ShelterCandidate(
                row.Id, row.Name, row.District, row.Address, row.Accessibility, row.Capacity, row.Occupied,
                new OperationalRecommendationEngine.LocationCoverage(null, null, null, null, null, row.District, row.District, row.District))),
            shelterRoutes);

        return new Recommendation(request, location, remaining, ranked,
            OperationalRecommendationEngine.PlanAllocation(ranked, remaining), shelterSuggestions, summary);
    }
}
