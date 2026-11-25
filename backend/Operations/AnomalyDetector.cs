namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Rule-based suspicious/anomalous request detection. Signals are explanations for a human
/// reviewer only: they never reject, delete or deprioritise a request automatically.
/// </summary>
public static class AnomalyDetector
{
    public sealed record RequestFacts(int Id, string? RequesterUserId, string RequestType, string Unit,
        decimal Quantity, string Priority, DateTime RequestedAt, int? GNDivisionId);

    public sealed record Signal(string Code, string Explanation);

    public const int BurstThreshold = 3;          // requests by one account within 24 hours
    public const int SpreadThreshold = 3;         // distinct GN divisions by one account within 7 days
    public const decimal QuantityMultiplier = 5;  // times the median for the same type and unit
    public const int MinimumSample = 5;

    public static IReadOnlyList<Signal> Evaluate(RequestFacts request, IReadOnlyCollection<RequestFacts> recent,
        DateTime? requesterCreatedAtUtc)
    {
        var signals = new List<Signal>();

        if (request.RequesterUserId is { Length: > 0 } owner)
        {
            var mine = recent.Where(row => row.RequesterUserId == owner).ToList();
            var burst = mine.Count(row => Math.Abs((row.RequestedAt - request.RequestedAt).TotalHours) <= 24);
            if (burst >= BurstThreshold)
                signals.Add(new("RequestBurst",
                    $"The same account submitted {burst} requests within 24 hours. Check whether they describe different needs."));

            var areas = mine.Where(row => row.GNDivisionId.HasValue
                    && Math.Abs((row.RequestedAt - request.RequestedAt).TotalDays) <= 7)
                .Select(row => row.GNDivisionId).Distinct().Count();
            if (areas >= SpreadThreshold)
                signals.Add(new("LocationSpread",
                    $"The same account reported needs in {areas} different GN divisions within 7 days. Confirm the locations."));

            if (requesterCreatedAtUtc is DateTime created && request.Priority == "Critical"
                && (request.RequestedAt - created).TotalHours is >= 0 and < 1)
                signals.Add(new("NewAccountCritical",
                    "A critical request was submitted within an hour of account registration. Verify contact details."));
        }

        var peers = recent.Where(row => row.Id != request.Id && row.RequestType == request.RequestType
                && row.Unit.Equals(request.Unit, StringComparison.OrdinalIgnoreCase))
            .Select(row => row.Quantity).Order().ToArray();
        if (peers.Length >= MinimumSample)
        {
            var median = peers.Length % 2 == 1
                ? peers[peers.Length / 2]
                : (peers[peers.Length / 2 - 1] + peers[peers.Length / 2]) / 2;
            if (median > 0 && request.Quantity > median * QuantityMultiplier)
                signals.Add(new("UnusualQuantity",
                    $"The requested quantity ({request.Quantity:0.##} {request.Unit}) is more than {QuantityMultiplier:0}× the median of {peers.Length} similar requests ({median:0.##})."));
        }
        return signals;
    }
}
