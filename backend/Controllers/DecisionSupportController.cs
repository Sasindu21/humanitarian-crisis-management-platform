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
            row.Priority, row.RequestedAt, row.QuantityRequested - row.Allocated, row.Crisis));
        return Ok(new
        {
            generatedAt = clock.GetUtcNow(),
            method = "Priority (Critical > High > Medium > Low), then longest waiting, then request number. Proposed quantities are advisory and are not reserved automatically.",
            groups = ShortageRanking.Rank(demand, stock, clock.GetUtcNow().UtcDateTime),
        });
    }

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
