namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Shortage scenario handling (advanced requirement 5): when open demand for a resource exceeds
/// available stock, competing requests are ranked and an advisory split is proposed.
/// The proposal is never applied automatically; a logistics officer reserves stock explicitly.
/// </summary>
public static class ShortageRanking
{
    public sealed record Demand(int RequestId, string RequestType, string Unit, string Priority,
        DateTime RequestedAt, decimal Remaining, string CrisisTitle);

    public sealed record Stock(string Code, string NameEnglish, string NameSinhala, string NameTamil, string Unit, decimal Available);

    public sealed record RankedRequest(int Rank, int RequestId, string Priority, double WaitingHours,
        decimal Remaining, decimal ProposedQuantity, string CrisisTitle, string Rationale);

    public sealed record ShortageGroup(string RequestType, string Unit, decimal Available, decimal Demand,
        decimal Shortfall, IReadOnlyList<RankedRequest> Requests);

    public static int PriorityWeight(string priority) => priority switch
    {
        "Critical" => 4,
        "High" => 3,
        "Medium" => 2,
        _ => 1,
    };

    public static IReadOnlyList<ShortageGroup> Rank(IEnumerable<Demand> demands, IReadOnlyCollection<Stock> stock, DateTime nowUtc)
    {
        var groups = new List<ShortageGroup>();
        foreach (var group in demands.Where(row => row.Remaining > 0)
                     .GroupBy(row => (row.RequestType, Unit: row.Unit.Trim().ToLowerInvariant())))
        {
            var available = stock
                .Where(row => row.Unit.Trim().Equals(group.Key.Unit, StringComparison.OrdinalIgnoreCase)
                    && OperationalRecommendationEngine.MatchesResourceType(group.Key.RequestType,
                        row.Code, row.NameEnglish, row.NameSinhala, row.NameTamil))
                .Sum(row => row.Available);
            var demand = group.Sum(row => row.Remaining);
            // Only true conflicts: several requests and not enough stock for all of them.
            if (demand <= available || group.Count() < 2) continue;

            var left = available;
            var ranked = group
                .OrderByDescending(row => PriorityWeight(row.Priority))
                .ThenBy(row => row.RequestedAt)
                .ThenBy(row => row.RequestId)
                .Select((row, index) =>
                {
                    var proposed = Math.Min(row.Remaining, left);
                    left -= proposed;
                    var waiting = Math.Max(0, (nowUtc - row.RequestedAt).TotalHours);
                    var rationale = proposed >= row.Remaining
                        ? $"{row.Priority} priority, waiting {waiting:0} h: fully covered from remaining stock."
                        : proposed > 0
                            ? $"{row.Priority} priority, waiting {waiting:0} h: partially covered; {row.Remaining - proposed:0.##} still needed."
                            : $"{row.Priority} priority, waiting {waiting:0} h: not covered; request partner support or alternatives.";
                    return new RankedRequest(index + 1, row.RequestId, row.Priority, Math.Round(waiting, 1),
                        row.Remaining, proposed, row.CrisisTitle, rationale);
                })
                .ToList();
            groups.Add(new ShortageGroup(group.First().RequestType, group.First().Unit, available, demand, demand - available, ranked));
        }
        return groups.OrderByDescending(row => row.Shortfall).ToList();
    }
}
