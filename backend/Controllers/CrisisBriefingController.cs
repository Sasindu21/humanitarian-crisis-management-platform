using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Automatic multilingual crisis briefings for authorised coordinators (advisory).</summary>
[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/crisis-reports/{id:int}/briefing")]
public sealed class CrisisBriefingController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    private static readonly string[] OpenStatuses = ["Pending", "Approved", "InProgress"];

    [HttpGet]
    [EndpointSummary("Generate a template-based crisis briefing in en, si or ta from current platform data")]
    public async Task<IActionResult> Get(int id, [FromQuery] string language = "en", CancellationToken ct = default)
    {
        if (language is not ("en" or "si" or "ta"))
            return ValidationProblem(new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary().With("language", "Use en, si or ta."));
        var report = await db.CrisisReports.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (report is null) return NotFound();

        var requests = await db.EmergencyRequests.AsNoTracking().Where(row => row.CrisisReportId == id)
            .Select(row => new { row.Id, row.Status, row.Priority, row.IsEscalated, row.RequestType, row.RequestedAt, row.UnitOfMeasure, row.QuantityRequested })
            .ToListAsync(ct);
        var open = requests.Where(row => OpenStatuses.Contains(row.Status)).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        bool Overdue(string priority, DateTime requestedAt) => priority switch
        {
            "Critical" => requestedAt < now.AddHours(-6),
            "High" => requestedAt < now.AddHours(-24),
            "Medium" => requestedAt < now.AddHours(-72),
            _ => requestedAt < now.AddDays(-7),
        };

        var requestIds = requests.Select(row => row.Id).ToList();
        var decisions = await db.TriageRecommendations.AsNoTracking().Where(row => requestIds.Contains(row.EmergencyRequestId))
            .SelectMany(row => row.Reviews).Where(review => review.Action != "Defer")
            .Select(review => review.Action).ToListAsync(ct);
        var shelters = await db.Shelters.AsNoTracking().Select(row => new { row.Capacity, row.Occupied }).ToListAsync(ct);
        var openSupply = await db.ResourceRequests.CountAsync(row => row.Status == "Open" || row.Status == "Pledged", ct);

        var allocated = await db.ResourceAllocations.AsNoTracking()
            .Where(row => requestIds.Contains(row.EmergencyRequestId) && row.Status != "Cancelled" && row.Status != "Rejected")
            .GroupBy(row => row.EmergencyRequestId).Select(group => new { group.Key, Total = group.Sum(row => row.QuantityAllocated) })
            .ToDictionaryAsync(row => row.Key, row => row.Total, ct);
        var stock = await db.ResourceInventories.AsNoTracking().Where(row => row.ResourceType.IsActive && row.QuantityAvailable > 0)
            .Select(row => new ShortageRanking.Stock(row.ResourceType.Code, row.ResourceType.NameEnglish, row.ResourceType.NameSinhala,
                row.ResourceType.NameTamil, row.ResourceType.UnitOfMeasure, row.QuantityAvailable))
            .ToListAsync(ct);
        var demand = open.Select(row => new ShortageRanking.Demand(row.Id, row.RequestType, row.UnitOfMeasure, row.Priority,
            row.RequestedAt, row.QuantityRequested - allocated.GetValueOrDefault(row.Id), report.Title));
        var shortItems = ShortageRanking.Rank(demand, stock, now).Where(group => group.Demand > group.Available)
            .Select(group => $"{group.RequestType} ({group.Unit})").Distinct().ToList();

        var facts = new CrisisBriefingFacts(
            report.Title, report.CrisisType, report.Severity, report.AffectedPeople,
            open.Count, open.Count(row => row.Priority == "Critical"), open.Count(row => row.IsEscalated),
            open.Count(row => Overdue(row.Priority, row.RequestedAt)), requests.Count(row => row.Status == "Fulfilled"),
            open.GroupBy(row => row.RequestType).OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
                .Select(group => (group.Key, group.Count())).ToList(),
            shelters.Sum(row => row.Capacity), shelters.Sum(row => row.Occupied), openSupply,
            decisions.Count, decisions.Count(action => action == "Override"), shortItems);
        return Ok(new
        {
            crisisReportId = id,
            language,
            generatedAt = clock.GetUtcNow(),
            method = "Template-based summary of platform data (no free-text generation). Advisory: verify before sharing.",
            lines = CrisisBriefing.Generate(facts, language),
        });
    }
}

internal static class ModelStateExtensions
{
    public static Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary With(
        this Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary state, string key, string message)
    {
        state.AddModelError(key, message);
        return state;
    }
}
