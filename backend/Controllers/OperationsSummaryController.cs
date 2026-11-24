using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/operations-summary")]
public sealed class OperationsSummaryController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var requests = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Status == "Pending" || row.Status == "Approved" || row.Status == "InProgress")
            .GroupBy(_ => 1)
            .Select(group => new { Open = group.Count(), Critical = group.Count(row => row.Priority == "Critical") })
            .SingleOrDefaultAsync(cancellationToken);

        var shelters = await db.Shelters.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new { Capacity = group.Sum(row => (long)row.Capacity), Occupied = group.Sum(row => (long)row.Occupied) })
            .SingleOrDefaultAsync(cancellationToken);

        return Ok(new
        {
            openRequests = requests?.Open ?? 0,
            criticalOpenRequests = requests?.Critical ?? 0,
            shelterCapacity = shelters?.Capacity ?? 0,
            occupiedShelterPlaces = shelters?.Occupied ?? 0,
            availableShelterPlaces = (shelters?.Capacity ?? 0) - (shelters?.Occupied ?? 0)
        });
    }
}
