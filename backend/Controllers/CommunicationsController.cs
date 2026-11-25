using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Administrator view of external notification channels and the delivery ledger.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/communications")]
public sealed class CommunicationsController(ApplicationDbContext db, IEnumerable<INotificationChannel> channels) : ControllerBase
{
    [HttpGet("status")]
    [EndpointSummary("Show which channels are configured and delivery totals by status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var totals = await db.CommunicationDeliveries.AsNoTracking()
            .GroupBy(row => new { row.Channel, row.Status })
            .Select(group => new { group.Key.Channel, group.Key.Status, Count = group.Count() })
            .ToListAsync(ct);
        return Ok(new
        {
            channels = channels.Select(channel => new { channel.Name, channel.Provider, channel.IsConfigured }),
            totals,
        });
    }

    [HttpGet("deliveries")]
    [EndpointSummary("List recent deliveries without message bodies or contact details")]
    public async Task<IActionResult> Deliveries(CancellationToken ct)
    {
        var rows = await db.CommunicationDeliveries.AsNoTracking()
            .OrderByDescending(row => row.Id).Take(100)
            .Select(row => new
            {
                row.Id, row.Channel, row.Provider, row.Status, row.Reason, row.Language,
                row.Attempts, row.LastError, row.EmergencyRequestId, row.CreatedAt, row.SentAt,
            })
            .ToListAsync(ct);
        return Ok(rows);
    }
}
