using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/volunteers")]
public sealed class VolunteersController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await (from profile in db.VolunteerProfiles.AsNoTracking()
                  join user in db.Users on profile.UserId equals user.Id
                  orderby user.FullName, profile.Id
                  select new { profile.Id, user.FullName, profile.Skills, profile.District, profile.Available, profile.Verified })
            .ToListAsync(ct));

    [HttpGet("me")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.ActorId();
        var profile = await db.VolunteerProfiles.AsNoTracking().Where(row => row.UserId == userId)
            .Select(row => new { row.Id, row.Skills, row.District, row.Available, row.Verified })
            .SingleOrDefaultAsync(ct);
        var assignments = profile is null ? [] : await AssignmentDetails(profile.Id, ct);
        return Ok(new { profile, assignments });
    }

    [HttpPut("me")]
    public async Task<IActionResult> SaveProfile(ProfileInput input, CancellationToken ct)
    {
        var userId = User.ActorId();
        var profile = await db.VolunteerProfiles.SingleOrDefaultAsync(row => row.UserId == userId, ct);
        if (profile is null)
        {
            profile = new VolunteerProfile { UserId = userId };
            db.VolunteerProfiles.Add(profile);
        }
        if (profile.Skills != input.Skills.Trim() || profile.District != input.District.Trim())
        {
            profile.Verified = false;
            profile.VerifiedBy = null;
            profile.VerifiedAt = null;
        }
        profile.Skills = input.Skills.Trim();
        profile.District = input.District.Trim();
        profile.Available = input.Available;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict(new { message = "A profile was saved in another session. Refresh before retrying." });
        }
        return NoContent();
    }

    [HttpPut("{id:int}/verification")]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<IActionResult> Verify(int id, CancellationToken ct)
    {
        var actor = User.ActorId();
        var now = DateTimeOffset.UtcNow;
        var affected = await db.VolunteerProfiles.Where(row => row.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Verified, true)
                .SetProperty(row => row.VerifiedBy, actor).SetProperty(row => row.VerifiedAt, now), ct);
        return affected == 0 ? NotFound() : NoContent();
    }

    [HttpGet("{id:int}/assignments")]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<IActionResult> Assignments(int id, CancellationToken ct) => Ok(await AssignmentDetails(id, ct));

    [HttpPost("{id:int}/assignments")]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<IActionResult> Assign(int id, AssignmentInput input, CancellationToken ct)
    {
        if (!await db.VolunteerProfiles.AnyAsync(row => row.Id == id && row.Verified && row.Available, ct))
            return Conflict(new { message = "Choose a verified volunteer who is available." });
        if (!await db.EmergencyRequests.AnyAsync(row => row.Id == input.EmergencyRequestId &&
                (row.Status == "Approved" || row.Status == "InProgress"), ct))
            return Conflict(new { message = "Choose an approved assistance request." });

        var assignment = new VolunteerAssignment
        {
            VolunteerProfileId = id,
            EmergencyRequestId = input.EmergencyRequestId,
            Task = input.Task.Trim(),
            AssignedBy = User.ActorId(),
            AssignedAt = DateTimeOffset.UtcNow
        };
        db.VolunteerAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { assignment.Id });
    }

    [HttpPut("assignments/{id:int}/complete")]
    public async Task<IActionResult> Complete(int id, CancellationToken ct)
    {
        var actor = User.ActorId();
        var now = DateTimeOffset.UtcNow;
        var updated = await db.VolunteerAssignments.Where(row => row.Id == id && row.VolunteerProfile.UserId == actor)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CompletedAt, row => row.CompletedAt ?? now), ct);
        return updated == 0 ? NotFound() : NoContent();
    }

    private async Task<object[]> AssignmentDetails(int id, CancellationToken ct) =>
        await db.VolunteerAssignments.AsNoTracking().Where(row => row.VolunteerProfileId == id)
            .OrderByDescending(row => row.AssignedAt)
            .Select(row => new { row.Id, row.EmergencyRequestId, row.Task, row.AssignedAt, row.CompletedAt })
            .ToArrayAsync(ct);

    public sealed record ProfileInput([Required, StringLength(250)] string Skills,
        [Required, StringLength(150)] string District, bool Available);

    public sealed record AssignmentInput([Range(1, int.MaxValue)] int EmergencyRequestId,
        [Required, StringLength(250)] string Task);
}
