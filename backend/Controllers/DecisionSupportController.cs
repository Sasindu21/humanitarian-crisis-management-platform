using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Advisory decision support: shortage ranking and suspicious-request signals.</summary>
[ApiController]
[Route("api")]
public sealed class DecisionSupportController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    private static readonly string[] OpenStatuses = ["Pending", "Approved", "InProgress"];

    [HttpGet("shortages")]
    [Authorize(Roles = OperationsAccess.Logistics)]
    [EndpointSummary("Rank competing open requests where demand exceeds available stock (advisory)")]
    public async Task<IActionResult> Shortages(CancellationToken ct)
    {
        var (demand, stock) = await LoadPositionAsync(ct);
        return Ok(new
        {
            generatedAt = clock.GetUtcNow(),
            method = RankingMethod,
            groups = ShortageRanking.Rank(demand, stock, clock.GetUtcNow().UtcDateTime),
        });
    }

    [HttpPost("shortages/simulation")]
    [Authorize(Roles = OperationsAccess.Logistics)]
    [EndpointSummary("What-if shortage scenario on a copy of current stock and demand; nothing is saved or reserved")]
    public async Task<IActionResult> Simulate(ShortageScenario scenario, CancellationToken ct)
    {
        var (demand, stock) = await LoadPositionAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var baseline = ShortageRanking.Rank(demand, stock, now);

        // Apply the hypothetical changes to in-memory copies only.
        var adjusted = stock.Select(row =>
        {
            var factor = scenario.StockChanges?.Where(change => change.ResourceTypeCode.Equals(row.Code, StringComparison.OrdinalIgnoreCase))
                .Select(change => (decimal?)change.PercentChange).FirstOrDefault();
            return factor is null ? row : row with { Available = Math.Max(0, Math.Round(row.Available * (100 + factor.Value) / 100m, 2)) };
        }).ToList();
        var hypothetical = (scenario.AdditionalDemand ?? []).Select((row, index) => new ShortageRanking.Demand(
            -(index + 1), row.RequestType, row.Unit.Trim(), row.Priority, now, row.Quantity, "Scenario (hypothetical)"));
        var simulated = ShortageRanking.Rank(demand.Concat(hypothetical), adjusted, now);

        return Ok(new
        {
            generatedAt = clock.GetUtcNow(),
            isSimulation = true,
            note = "Simulation only. Stock, requests and allocations are unchanged. Hypothetical requests have negative numbers.",
            method = RankingMethod,
            baseline = Totals(baseline),
            simulated = Totals(simulated),
            groups = simulated,
        });

        static object Totals(IReadOnlyList<ShortageRanking.ShortageGroup> groups) => new
        {
            shortageGroups = groups.Count,
            totalShortfall = groups.Sum(row => row.Shortfall),
            requestsNotCovered = groups.Sum(row => row.Requests.Count(request => request.ProposedQuantity == 0)),
        };
    }

    private const string RankingMethod = "Priority (Critical > High > Medium > Low), then longest waiting, then request number. Proposed quantities are advisory and are not reserved automatically.";

    private async Task<(List<ShortageRanking.Demand> Demand, List<ShortageRanking.Stock> Stock)> LoadPositionAsync(CancellationToken ct)
    {
        var requests = await db.EmergencyRequests.AsNoTracking()
            .Where(row => OpenStatuses.Contains(row.Status))
            .Select(row => new
            {
                row.Id, row.RequestType, row.UnitOfMeasure, row.Priority, row.RequestedAt, row.QuantityRequested,
                Crisis = row.CrisisReport.Title,
                Allocated = db.ResourceAllocations
                    .Where(allocation => allocation.EmergencyRequestId == row.Id
                        && allocation.Status != "Cancelled" && allocation.Status != "Rejected")
                    .Sum(allocation => (decimal?)allocation.QuantityAllocated) ?? 0m,
            })
            .ToListAsync(ct);
        var stock = await db.ResourceInventories.AsNoTracking()
            .Where(row => row.ResourceType.IsActive && row.QuantityAvailable > 0)
            .Select(row => new ShortageRanking.Stock(row.ResourceType.Code, row.ResourceType.NameEnglish,
                row.ResourceType.NameSinhala, row.ResourceType.NameTamil, row.ResourceType.UnitOfMeasure, row.QuantityAvailable))
            .ToListAsync(ct);
        var demand = requests.Select(row => new ShortageRanking.Demand(row.Id, row.RequestType, row.UnitOfMeasure,
            row.Priority, row.RequestedAt, row.QuantityRequested - row.Allocated, row.Crisis)).ToList();
        return (demand, stock);
    }

    public sealed record StockChange(
        [Required, StringLength(50)] string ResourceTypeCode,
        [Range(-100, 1000)] decimal PercentChange);

    public sealed record HypotheticalDemand(
        [Required, RegularExpression("^(Food|Water|Medicine|Shelter|Rescue|Transport|Accessibility)$")] string RequestType,
        [Required, StringLength(30)] string Unit,
        [Range(typeof(decimal), "0.01", "1000000")] decimal Quantity,
        [Required, RegularExpression("^(Low|Medium|High|Critical)$")] string Priority);

    public sealed record ShortageScenario(
        [MaxLength(20)] IReadOnlyList<StockChange>? StockChanges,
        [MaxLength(20)] IReadOnlyList<HypotheticalDemand>? AdditionalDemand);

    [HttpGet("triage/{requestId:int}/anomaly-signals")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Explain suspicious or anomalous patterns for human review (never auto-rejects)")]
    public async Task<IActionResult> AnomalySignals(int requestId, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == requestId, ct);
        if (request is null) return NotFound();
        var since = request.RequestedAt.AddDays(-30);
        var until = request.RequestedAt.AddDays(7);
        var recent = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.RequestedAt >= since && row.RequestedAt <= until)
            .Select(row => new AnomalyDetector.RequestFacts(row.Id, row.RequesterUserId, row.RequestType,
                row.UnitOfMeasure, row.QuantityRequested, row.Priority, row.RequestedAt, row.GNDivisionId))
            .ToListAsync(ct);
        DateTime? created = request.RequesterUserId is null ? null
            : await db.Users.AsNoTracking().Where(user => user.Id == request.RequesterUserId)
                .Select(user => (DateTime?)user.CreatedAt).SingleOrDefaultAsync(ct);
        var facts = new AnomalyDetector.RequestFacts(request.Id, request.RequesterUserId, request.RequestType,
            request.UnitOfMeasure, request.QuantityRequested, request.Priority, request.RequestedAt, request.GNDivisionId);
        return Ok(new
        {
            requestId,
            signals = AnomalyDetector.Evaluate(facts, recent, created),
            note = "Signals support human review only. They do not change the request's status or priority.",
        });
    }
}
