using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class CaseNotificationsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var userId = User.ActorId();
        return Ok(await db.CaseNotifications.AsNoTracking().Where(row => row.UserId == userId)
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).Take(100)
            .Select(row => new { row.Id, row.EmergencyRequestId, row.Message, row.CreatedAt, row.ReadAt })
            .ToListAsync(cancellationToken));
    }

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken)
    {
        var userId = User.ActorId();
        var now = DateTimeOffset.UtcNow;
        var affected = await db.CaseNotifications.Where(row => row.Id == id && row.UserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ReadAt, row => row.ReadAt ?? now), cancellationToken);
        return affected == 0 ? NotFound() : NoContent();
    }
}
