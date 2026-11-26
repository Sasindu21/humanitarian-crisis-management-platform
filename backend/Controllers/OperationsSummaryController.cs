using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/operations-summary")]
public sealed class OperationsSummaryController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var requests = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Status == "Pending" || row.Status == "Approved" || row.Status == "InProgress")
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Open = group.Count(),
                Critical = group.Count(row => row.Priority == "Critical"),
                Escalated = group.Count(row => row.IsEscalated),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // Response targets per priority; open requests older than their target are overdue.
        var now = clock.GetUtcNow().UtcDateTime;
        var criticalDue = now.AddHours(-6);
        var highDue = now.AddHours(-24);
        var mediumDue = now.AddHours(-72);
        var lowDue = now.AddDays(-7);
        var overdue = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Status == "Pending" || row.Status == "Approved" || row.Status == "InProgress")
            .CountAsync(row =>
                (row.Priority == "Critical" && row.RequestedAt < criticalDue)
                || (row.Priority == "High" && row.RequestedAt < highDue)
                || (row.Priority == "Medium" && row.RequestedAt < mediumDue)
                || (row.Priority == "Low" && row.RequestedAt < lowDue), cancellationToken);

        var firstResponses = await db.ResourceAllocations.AsNoTracking()
            .GroupBy(row => row.EmergencyRequestId)
            .Select(group => new { RequestId = group.Key, First = group.Min(row => row.AllocatedAt) })
            .Join(db.EmergencyRequests.AsNoTracking(), first => first.RequestId, request => request.Id,
                (first, request) => new { first.First, request.RequestedAt })
            .ToListAsync(cancellationToken);
        double? averageResponseHours = firstResponses.Count == 0 ? null
            : Math.Round(firstResponses.Average(row => Math.Max(0, (row.First - row.RequestedAt).TotalHours)), 1);

        var shelters = await db.Shelters.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new { Capacity = group.Sum(row => (long)row.Capacity), Occupied = group.Sum(row => (long)row.Occupied) })
            .SingleOrDefaultAsync(cancellationToken);

        return Ok(new
        {
            openRequests = requests?.Open ?? 0,
            criticalOpenRequests = requests?.Critical ?? 0,
            escalatedRequests = requests?.Escalated ?? 0,
            overdueRequests = overdue,
            averageFirstResponseHours = averageResponseHours,
            shelterCapacity = shelters?.Capacity ?? 0,
            occupiedShelterPlaces = shelters?.Occupied ?? 0,
            availableShelterPlaces = (shelters?.Capacity ?? 0) - (shelters?.Occupied ?? 0)
        });
    }
}
