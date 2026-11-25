using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/demand-forecast")]
public sealed class DemandForecastController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var today = clock.GetUtcNow().UtcDateTime.Date;
        var start = today.AddDays(-7);
        var rows = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.RequestedAt >= start && row.RequestedAt < today && row.Status != "Cancelled")
            .GroupBy(row => new { row.RequestType, row.UnitOfMeasure })
            .Select(group => new
            {
                group.Key.RequestType,
                group.Key.UnitOfMeasure,
                requestCount = group.Count(),
                requestedQuantity = group.Sum(row => row.QuantityRequested)
            })
            .OrderBy(row => row.RequestType).ThenBy(row => row.UnitOfMeasure)
            .ToListAsync(cancellationToken);

        // A persistence forecast carries the previous complete week's demand forward.
        // It estimates new requests, independently of stock and outstanding commitments.
        return Ok(new
        {
            historyStart = start.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            forecastStart = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            rows = rows.Select(row => new
            {
                row.RequestType,
                row.UnitOfMeasure,
                row.requestCount,
                estimatedQuantity = row.requestedQuantity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            })
        });
    }
}
