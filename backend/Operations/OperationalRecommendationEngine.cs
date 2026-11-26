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

    internal static ResourceSuggestion[] MatchResources(
        string requestType,
        string requestUnit,
        decimal quantityRemaining,
        LocationContext location,
        IEnumerable<ResourceCandidate> candidates)
    {
        if (quantityRemaining <= 0 || !ResourceTerms.TryGetValue(requestType, out var terms))
            return [];

        return candidates
            .Where(candidate => candidate.QuantityAvailable > 0
                && candidate.UnitOfMeasure.Equals(requestUnit.Trim(), StringComparison.OrdinalIgnoreCase)
                && ContainsAny($"{candidate.Code} {candidate.NameEnglish} {candidate.NameSinhala} {candidate.NameTamil}", terms))
            .Select(candidate =>
            {
                var match = MatchLocation(location, candidate.Location, candidate.StorageLocation);
                var quantity = Math.Min(candidate.QuantityAvailable, quantityRemaining);
                var coverage = (double)(quantity / quantityRemaining);
                var score = (int)Math.Round(match.Score * 0.35 + coverage * 65, MidpointRounding.AwayFromZero);
                var reasons = new[]
                {
                    $"Active resource type matches the {requestType} request.",
                    candidate.QuantityAvailable >= quantityRemaining
                        ? $"Available stock can cover the remaining {quantityRemaining:0.##} {requestUnit}."
                        : $"Available stock covers {quantity:0.##} of the remaining {quantityRemaining:0.##} {requestUnit}.",
                    match.Reason
                };
                return new ResourceSuggestion(candidate.Id, candidate.NameEnglish, candidate.QuantityAvailable,
                    quantity, candidate.UnitOfMeasure, candidate.StorageLocation, score, reasons);
            })
            .OrderByDescending(candidate => candidate.Score)
            .ThenByDescending(candidate => candidate.QuantityAvailable)
            .ThenBy(candidate => candidate.Id)
            .Take(8)
            .ToArray();
    }

    internal static ShelterSuggestion[] MatchShelters(
        string requestType,
        string description,
        int peopleRemaining,
        LocationContext location,
        IEnumerable<ShelterCandidate> candidates)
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
                var matchedRequirements = requirements
                    .Where(requirement => ContainsAny(candidate.Candidate.Accessibility, requirement.Terms))
                    .Select(requirement => requirement.Name)
                    .ToArray();
                var coverage = Math.Min(1d, (double)candidate.Available / peopleRemaining);
                var suitability = requirements.Length == 0 ? 1d : (double)matchedRequirements.Length / requirements.Length;
                var score = (int)Math.Round(coverage * 45 + locationMatch.Score * 0.30 + suitability * 25,
                    MidpointRounding.AwayFromZero);
                var reasons = new List<string>
                {
                    candidate.Available >= peopleRemaining
                        ? $"Available capacity can accommodate all {peopleRemaining} remaining people."
                        : $"Available capacity accommodates {candidate.Available} of {peopleRemaining} remaining people.",
                    locationMatch.Reason
                };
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
                    candidate.Candidate.Address, candidate.Available, score, reasons.ToArray());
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
        string[] Reasons);

    internal sealed record ShelterSuggestion(
        int Id,
        string Name,
        string District,
        string Address,
        int AvailablePlaces,
        int Score,
        string[] Reasons);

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
