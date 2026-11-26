using HumanitarianCrisis.Api.Services;

namespace HumanitarianCrisis.Api.Operations;

internal static class OperationalRecommendationEngine
{
    private static readonly IReadOnlyDictionary<string, string[]> ResourceTerms =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Food"] = ["food", "rice", "meal", "ration", "ආහාර", "සහල්", "உணவு", "அரிசி"],
            ["Water"] = ["water", "drinking", "ජල", "වතුර", "நீர்", "தண்ணீர்"],
            ["Medicine"] = ["medicine", "medical", "first aid", "ඖෂධ", "වෛද්‍ය", "மருந்து", "மருத்துவ"],
            ["Shelter"] = ["shelter", "tent", "housing", "නිවාස", "නවාතැන්", "தங்குமிடம்", "முகாம்"],
            ["Rescue"] = ["rescue", "boat", "life jacket", "ගලවාගැනීම", "බෝට්ටු", "மீட்பு", "படகு"],
            ["Transport"] = ["vehicle", "transport", "van", "bus", "tractor", "වාහන", "ප්‍රවාහන", "வாகன", "போக்குவரத்து"],
            ["Accessibility"] = ["wheelchair", "accessible", "ramp", "mobility aid", "රෝද පුටු", "ආබාධ", "சக்கர நாற்காலி", "மாற்றுத்திறன்"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> VolunteerTerms =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Food"] = ["food", "distribution", "logistics", "cook", "warehouse", "ආහාර", "බෙදාහැරීම", "உணவு", "விநியோகம்"],
            ["Water"] = ["water", "wash", "sanitation", "purification", "plumbing", "ජල", "ජලය", "நீர்", "தண்ணீர்", "சுகாதாரம்"],
            ["Medicine"] = ["medical", "doctor", "nurse", "first aid", "paramedic", "pharmacy", "වෛද්‍ය", "හෙද", "ප්‍රථමාධාර", "மருத்துவ", "செவிலியர்", "முதலுதவி"],
            ["Shelter"] = ["shelter", "construction", "logistics", "accessibility", "childcare", "නිවාස", "නවාතැන්", "தங்குமிடம்", "முகாம்"],
            ["Rescue"] = ["rescue", "search", "boat", "lifeguard", "swimming", "ගලවාගැනීම", "බෝට්ටු", "மீட்பு", "படகு"],
            ["Transport"] = ["driver", "driving", "transport", "vehicle", "logistics", "රියදුරු", "ප්‍රවාහන", "ஓட்டுநர்", "போக்குவரத்து"],
            ["Accessibility"] = ["accessibility", "disability", "care", "sign language", "nursing", "ආබාධ", "රැකවරණ", "மாற்றுத்திறன்", "பராமரிப்பு"]
        };

    private static readonly Requirement[] SuitabilityRequirements =
    [
        new("wheelchair access", ["wheelchair", "wheel-chair", "රෝද පුටු", "சக்கர நாற்காலி"]),
        new("medical support", ["medical", "nurse", "doctor", "oxygen", "වෛද්‍ය", "ඔක්සිජන්", "மருத்துவ", "ஆக்சிஜன்"]),
        new("child-friendly facilities", ["child", "children", "infant", "baby", "ළමා", "දරුව", "குழந்தை", "சிறுவர்"]),
        new("elderly support", ["elderly", "older adult", "වැඩිහිටි", "முதியோர்"])
    ];

    /// <summary>True when a resource type serves the given request type (shared by matching and shortage ranking).</summary>
    internal static bool MatchesResourceType(string requestType, string code, string nameEnglish, string nameSinhala, string nameTamil) =>
        ResourceTerms.TryGetValue(requestType, out var terms) && ContainsAny($"{code} {nameEnglish} {nameSinhala} {nameTamil}", terms);

    /// <summary>
    /// Weights by request priority: the more urgent the request, the more travel time matters
    /// relative to how much of the need one source can cover. Suitability always counts 15%.
    /// </summary>
    internal static (double Proximity, double Coverage, double Suitability) WeightsFor(string priority) => priority switch
    {
        "Critical" => (0.45, 0.40, 0.15),
        "High" => (0.40, 0.45, 0.15),
        "Low" => (0.20, 0.65, 0.15),
        _ => (0.30, 0.55, 0.15),
    };

    /// <summary>Travel times beyond this many minutes earn no proximity credit.</summary>
    internal const double MaxUsefulTravelMinutes = 240;

    /// <summary>Average assumed road speed for an estimated travel time when only straight-line distance is known.</summary>
    internal const double EstimatedRoadSpeedKmh = 35;

    /// <summary>Straight-line distances are lengthened by this factor to approximate the road distance.</summary>
    internal const double EstimatedRoadFactor = 1.4;

    /// <summary>Travel minutes used for scoring: the routed time, or a labelled estimate from straight-line distance.</summary>
    internal static double TravelMinutes(RouteEstimate route) =>
        route.DurationMinutes ?? route.DistanceKm * EstimatedRoadFactor / EstimatedRoadSpeedKmh * 60;

    internal static ResourceSuggestion[] MatchResources(
        string requestType,
        string requestUnit,
        decimal quantityRemaining,
        LocationContext location,
        IEnumerable<ResourceCandidate> candidates,
        string priority = "Medium",
        string description = "",
        IReadOnlyDictionary<int, RouteEstimate>? routes = null)
    {
        if (quantityRemaining <= 0 || !ResourceTerms.TryGetValue(requestType, out var terms))
            return [];

        var weights = WeightsFor(priority);
        var requirements = SuitabilityRequirements
            .Where(requirement => ContainsAny(description, requirement.Terms)
                || (requirement.Name == "wheelchair access" && requestType.Equals("Accessibility", StringComparison.OrdinalIgnoreCase)
                    && ContainsAny(description, ["wheelchair", "mobility", "රෝද පුටු", "சக்கர நாற்காலி"])))
            .ToArray();

        var ranked = candidates
            .Where(candidate => candidate.QuantityAvailable > 0
                && candidate.UnitOfMeasure.Equals(requestUnit.Trim(), StringComparison.OrdinalIgnoreCase)
                && ContainsAny($"{candidate.Code} {candidate.NameEnglish} {candidate.NameSinhala} {candidate.NameTamil}", terms))
            .Select(candidate =>
            {
                var match = MatchLocation(location, candidate.Location, candidate.StorageLocation);
                var quantity = Math.Min(candidate.QuantityAvailable, quantityRemaining);
                var coverage = (double)(quantity / quantityRemaining);
                RouteEstimate? route = null;
                routes?.TryGetValue(candidate.Id, out route);

                double proximity;
                string distanceReason;
                double? minutes = null;
                if (route is not null)
                {
                    minutes = Math.Round(TravelMinutes(route), 0);
                    proximity = Math.Clamp(1 - minutes.Value / MaxUsefulTravelMinutes, 0, 1);
                    distanceReason = route.DurationMinutes is not null
                        ? $"Road distance {route.DistanceKm:0.#} km, about {minutes:0} min by road ({route.Source})."
                        : $"Straight-line distance {route.DistanceKm:0.#} km; estimated {minutes:0} min by road (routing unavailable, estimate only).";
                }
                else
                {
                    // No coordinates on the request or the stock: fall back to administrative areas.
                    proximity = match.Score / 100d;
                    distanceReason = "Travel distance not calculated: the request or the stock location has no map coordinates.";
                }

                var stockText = $"{candidate.NameEnglish} {candidate.StorageLocation}";
                var matched = requirements.Where(requirement => ContainsAny(stockText, requirement.Terms)).Select(r => r.Name).ToArray();
                var suitability = requirements.Length == 0 ? 1d : (double)matched.Length / requirements.Length;
                var score = (int)Math.Round(100 * (weights.Proximity * proximity + weights.Coverage * coverage + weights.Suitability * suitability),
                    MidpointRounding.AwayFromZero);

                var reasons = new List<string>
                {
                    $"Active resource type matches the {requestType} request.",
                    candidate.QuantityAvailable >= quantityRemaining
                        ? $"Available stock can cover the remaining {quantityRemaining:0.##} {requestUnit}."
                        : $"Available stock covers {quantity:0.##} of the remaining {quantityRemaining:0.##} {requestUnit}.",
                    distanceReason,
                    match.Reason,
                    $"{priority} priority: travel time weighs {weights.Proximity:P0} of the score, quantity coverage {weights.Coverage:P0}."
                };
                if (requirements.Length > 0)
                {
                    if (matched.Length > 0) reasons.Add($"Stock record mentions: {string.Join(", ", matched)}.");
                    var unmatched = requirements.Select(r => r.Name).Except(matched, StringComparer.Ordinal).ToArray();
                    if (unmatched.Length > 0) reasons.Add($"Suitability is unconfirmed for: {string.Join(", ", unmatched)}; check before dispatch.");
                }
                return new ResourceSuggestion(candidate.Id, candidate.NameEnglish, candidate.QuantityAvailable,
                    quantity, candidate.UnitOfMeasure, candidate.StorageLocation, score, reasons.ToArray(),
                    route?.DistanceKm, minutes, route?.Source ?? "NotCalculated", route is not null && route.DurationMinutes is null);
            })
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.TravelMinutes ?? double.MaxValue)
            .ThenByDescending(candidate => candidate.QuantityAvailable)
            .ThenBy(candidate => candidate.Id)
            .Take(8)
            .ToArray();

        return ranked.Select((row, index) => row with { Role = index == 0 ? "Recommended" : "Alternative" }).ToArray();
    }

    /// <summary>
    /// Advisory split across ranked sources until the remaining quantity is covered. Nothing is
    /// reserved: a logistics officer must approve each reservation.
    /// </summary>
    internal static AllocationPlan PlanAllocation(IReadOnlyList<ResourceSuggestion> ranked, decimal quantityRemaining)
    {
        var steps = new List<AllocationPlanStep>();
        var left = Math.Max(0, quantityRemaining);
        foreach (var row in ranked)
        {
            if (left <= 0) break;
            var take = Math.Min(row.QuantityAvailable, left);
            if (take <= 0) continue;
            steps.Add(new AllocationPlanStep(row.Id, row.ResourceName, row.StorageLocation, take, row.UnitOfMeasure, row.TravelMinutes));
            left -= take;
        }
        var slowest = steps.Where(step => step.TravelMinutes is not null).Select(step => step.TravelMinutes!.Value).DefaultIfEmpty().Max();
        var summary = steps.Count == 0
            ? "No matching stock is available; raise a supply request to a partner organisation."
            : left > 0
                ? $"Available matching stock covers {quantityRemaining - left:0.##} of {quantityRemaining:0.##}; {left:0.##} is still needed. Raise a supply request for the remainder."
                : steps.Count == 1
                    ? "One source can cover the whole remaining need."
                    : $"Split across {steps.Count} sources to cover the whole remaining need.";
        return new AllocationPlan(steps, quantityRemaining - left, left, steps.Any(step => step.TravelMinutes is not null) ? slowest : null,
            summary, HumanApprovalRequired: true);
    }

    internal static ShelterSuggestion[] MatchShelters(
        string requestType,
        string description,
        int peopleRemaining,
        LocationContext location,
        IEnumerable<ShelterCandidate> candidates,
        IReadOnlyDictionary<int, RouteEstimate>? routes = null)
    {
        if (!requestType.Equals("Shelter", StringComparison.OrdinalIgnoreCase) || peopleRemaining <= 0)
            return [];

        var requirements = SuitabilityRequirements
            .Where(requirement => ContainsAny(description, requirement.Terms))
            .ToArray();

        return candidates
            .Select(candidate => new
            {
                Candidate = candidate,
                Available = Math.Max(0, candidate.Capacity - candidate.Occupied)
            })
            .Where(candidate => candidate.Available > 0)
            .Select(candidate =>
            {
                var locationMatch = MatchLocation(location, candidate.Candidate.Coverage, candidate.Candidate.District);
                RouteEstimate? route = null;
                routes?.TryGetValue(candidate.Candidate.Id, out route);
                double? minutes = route is null ? null : Math.Round(TravelMinutes(route), 0);
                // With coordinates, nearness by travel time replaces the administrative-area match.
                var nearness = minutes is null ? locationMatch.Score : 100 * Math.Clamp(1 - minutes.Value / MaxUsefulTravelMinutes, 0, 1);
                var matchedRequirements = requirements
                    .Where(requirement => ContainsAny(candidate.Candidate.Accessibility, requirement.Terms))
                    .Select(requirement => requirement.Name)
                    .ToArray();
                var coverage = Math.Min(1d, (double)candidate.Available / peopleRemaining);
                var suitability = requirements.Length == 0 ? 1d : (double)matchedRequirements.Length / requirements.Length;
                var score = (int)Math.Round(coverage * 45 + nearness * 0.30 + suitability * 25,
                    MidpointRounding.AwayFromZero);
                var reasons = new List<string>
                {
                    candidate.Available >= peopleRemaining
                        ? $"Available capacity can accommodate all {peopleRemaining} remaining people."
                        : $"Available capacity accommodates {candidate.Available} of {peopleRemaining} remaining people.",
                    locationMatch.Reason
                };
                if (route is not null)
                    reasons.Add(route.DurationMinutes is not null
                        ? $"Road distance {route.DistanceKm:0.#} km, about {minutes:0} min by road ({route.Source})."
                        : $"Straight-line distance {route.DistanceKm:0.#} km; estimated {minutes:0} min by road (routing unavailable, estimate only).");
                if (requirements.Length == 0)
                    reasons.Add("No special accessibility requirement was detected in the request; confirm suitability locally.");
                else
                {
                    if (matchedRequirements.Length > 0)
                        reasons.Add($"Listed facilities match: {string.Join(", ", matchedRequirements)}.");
                    var unmatched = requirements.Select(requirement => requirement.Name)
                        .Except(matchedRequirements, StringComparer.Ordinal).ToArray();
                    if (unmatched.Length > 0)
                        reasons.Add($"Suitability is unconfirmed for: {string.Join(", ", unmatched)}.");
                }
                return new ShelterSuggestion(candidate.Candidate.Id, candidate.Candidate.Name, candidate.Candidate.District,
                    candidate.Candidate.Address, candidate.Available, score, reasons.ToArray(),
                    route?.DistanceKm, minutes, route?.Source ?? "NotCalculated");
            })
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Id)
            .Take(8)
            .ToArray();
    }

    internal static VolunteerSuggestion[] MatchVolunteers(
        string requestType,
        LocationContext location,
        IEnumerable<VolunteerCandidate> candidates)
    {
        if (!VolunteerTerms.TryGetValue(requestType, out var terms))
            return [];

        return candidates
            .Where(candidate => candidate.Verified && candidate.Available && ContainsAny(candidate.Skills, terms))
            .Select(candidate =>
            {
                var locationMatch = MatchLocation(location, candidate.Coverage, candidate.District);
                var score = 75 + (int)Math.Round(locationMatch.Score * 0.25, MidpointRounding.AwayFromZero);
                return new VolunteerSuggestion(candidate.Id, candidate.FullName, candidate.District, candidate.Skills,
                    score, [
                        "Volunteer is verified and marked available.",
                        $"Profile skills match the {requestType} request.",
                        locationMatch.Reason
                    ]);
            })
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.FullName)
            .Take(10)
            .ToArray();
    }

    private static LocationMatch MatchLocation(LocationContext request, LocationCoverage candidate, string fallback)
    {
        if (request.GnDivisionId.HasValue && candidate.GnDivisionId == request.GnDivisionId)
            return new LocationMatch(100, "Same GN division.");
        if (request.DistrictId.HasValue && candidate.DistrictId == request.DistrictId)
            return new LocationMatch(80, "Same district.");

        var requestNames = request.Names.OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
        var candidateNames = candidate.Names.OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
        if (requestNames.Any(requestName => ContainsAny(fallback, [requestName]))
            || requestNames.Any(requestName => candidateNames.Any(candidateName =>
                requestName.Equals(candidateName, StringComparison.OrdinalIgnoreCase))))
            return new LocationMatch(65, "Reported locality matches the recorded location label; no coordinates are available for distance calculation.");

        if (request.DistrictId.HasValue && candidate.DistrictId.HasValue)
            return new LocationMatch(15, "Recorded stock location is in another district; transport distance is unknown.");
        return new LocationMatch(35, "No locality match was confirmed; location coverage or travel distance is unknown.");
    }

    private static bool ContainsAny(string text, IEnumerable<string> terms) =>
        terms.Any(term => !string.IsNullOrWhiteSpace(term)
            && text.Contains(term, StringComparison.OrdinalIgnoreCase));

    internal sealed record LocationContext(
        int? GnDivisionId,
        int? DistrictId,
        string? GnEnglish,
        string? GnSinhala,
        string? GnTamil,
        string? DistrictEnglish,
        string? DistrictSinhala,
        string? DistrictTamil,
        string? CrisisLocation)
    {
        internal string?[] Names =>
        [
            GnEnglish, GnSinhala, GnTamil,
            DistrictEnglish, DistrictSinhala, DistrictTamil, CrisisLocation
        ];
    }

    internal sealed record LocationCoverage(
        int? GnDivisionId,
        int? DistrictId,
        string? GnEnglish,
        string? GnSinhala,
        string? GnTamil,
        string? DistrictEnglish,
        string? DistrictSinhala,
        string? DistrictTamil)
    {
        internal string?[] Names =>
        [GnEnglish, GnSinhala, GnTamil, DistrictEnglish, DistrictSinhala, DistrictTamil];
    }

    internal sealed record ResourceCandidate(
        int Id,
        string Code,
        string NameEnglish,
        string NameSinhala,
        string NameTamil,
        string UnitOfMeasure,
        decimal QuantityAvailable,
        string StorageLocation,
        LocationCoverage Location);

    internal sealed record ShelterCandidate(
        int Id,
        string Name,
        string District,
        string Address,
        string Accessibility,
        int Capacity,
        int Occupied,
        LocationCoverage Coverage);

    internal sealed record VolunteerCandidate(
        int Id,
        string FullName,
        string Skills,
        string District,
        bool Available,
        bool Verified,
        LocationCoverage Coverage);

    internal sealed record ResourceSuggestion(
        int Id,
        string ResourceName,
        decimal QuantityAvailable,
        decimal SuggestedQuantity,
        string UnitOfMeasure,
        string StorageLocation,
        int Score,
        string[] Reasons,
        double? DistanceKm = null,
        double? TravelMinutes = null,
        string DistanceSource = "NotCalculated",
        bool TravelTimeEstimated = false,
        string Role = "Alternative");

    internal sealed record AllocationPlanStep(int ResourceInventoryId, string ResourceName, string StorageLocation,
        decimal Quantity, string UnitOfMeasure, double? TravelMinutes);

    internal sealed record AllocationPlan(IReadOnlyList<AllocationPlanStep> Steps, decimal QuantityCovered, decimal QuantityUncovered,
        double? SlowestTravelMinutes, string Summary, bool HumanApprovalRequired);

    internal sealed record ShelterSuggestion(
        int Id,
        string Name,
        string District,
        string Address,
        int AvailablePlaces,
        int Score,
        string[] Reasons,
        double? DistanceKm = null,
        double? TravelMinutes = null,
        string DistanceSource = "NotCalculated");

    internal sealed record VolunteerSuggestion(
        int Id,
        string FullName,
        string District,
        string Skills,
        int Score,
        string[] Reasons);

    private sealed record LocationMatch(int Score, string Reason);
    private sealed record Requirement(string Name, string[] Terms);
}
