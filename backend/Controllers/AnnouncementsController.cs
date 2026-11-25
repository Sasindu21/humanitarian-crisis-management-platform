using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Verified emergency announcements published by case-management staff.</summary>
[ApiController]
[Authorize]
[Route("api/announcements")]
public sealed class AnnouncementsController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List current announcements, optionally for one district")]
    public async Task<IActionResult> Current([FromQuery] int? districtId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        // SQLite cannot compare DateTimeOffset in SQL; the active window is small, so filter expiry in memory.
        var rows = await db.Announcements(districtId).ToListAsync(ct);
        return Ok(rows.Where(row => row.ExpiresAt is null || row.ExpiresAt > now)
            .OrderByDescending(row => row.PublishedAt).Take(50)
            .Select(row => new
            {
                row.Id, row.Title, row.Message, row.Severity, row.Language,
                row.DistrictId, District = row.District?.NameEnglish, row.PublishedAt, row.ExpiresAt,
            }));
    }

    [HttpPost]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Publish an emergency announcement")]
    public async Task<IActionResult> Publish(AnnouncementInput input, CancellationToken ct)
    {
        if (input.DistrictId is int districtId && !await db.Districts.AnyAsync(row => row.Id == districtId, ct))
            return ValidationProblem(detail: "The selected district does not exist.");
        var now = clock.GetUtcNow();
        if (input.ExpiresInHours is int hours && hours <= 0)
            return ValidationProblem(detail: "Expiry must be in the future.");
        var announcement = new EmergencyAnnouncement
        {
            Title = input.Title.Trim(),
            Message = input.Message.Trim(),
            Severity = input.Severity,
            Language = input.Language,
            DistrictId = input.DistrictId,
            CreatedByUserId = User.ActorId(),
            PublishedAt = now,
            ExpiresAt = input.ExpiresInHours is int validHours ? now.AddHours(validHours) : null,
        };
        db.EmergencyAnnouncements.Add(announcement);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Current), new { id = announcement.Id }, new { announcement.Id });
    }

    [HttpPut("{id:int}/withdraw")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Withdraw a published announcement")]
    public async Task<IActionResult> Withdraw(int id, CancellationToken ct)
    {
        var announcement = await db.EmergencyAnnouncements.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (announcement is null) return NotFound();
        announcement.WithdrawnAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public sealed record AnnouncementInput(
        [Required, StringLength(150, MinimumLength = 3)] string Title,
        [Required, StringLength(1000, MinimumLength = 3)] string Message,
        [Required, RegularExpression("^(Information|Advisory|Warning|Emergency)$")] string Severity,
        [Required, RegularExpression("^(en|si|ta)$")] string Language,
        int? DistrictId,
        [Range(1, 720)] int? ExpiresInHours);
}

internal static class AnnouncementQueries
{
    public static IQueryable<EmergencyAnnouncement> Announcements(this ApplicationDbContext db, int? districtId) =>
        db.EmergencyAnnouncements.AsNoTracking().Include(row => row.District)
            .Where(row => row.WithdrawnAt == null
                && (districtId == null || row.DistrictId == null || row.DistrictId == districtId));
}
