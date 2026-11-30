using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Cases)]
[Route("api/case-workflow")]
public sealed class CaseWorkflowController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await db.EmergencyRequests.AsNoTracking()
        .Select(row => new { row.Id, row.AssignedCaseWorkerId, row.IsEscalated }).ToArrayAsync(ct));

    [HttpGet("staff")]
    public async Task<IActionResult> Staff(CancellationToken ct)
    {
        var staff = from user in db.Users.AsNoTracking()
                    join membership in db.UserRoles on user.Id equals membership.UserId
                    join role in db.Roles on membership.RoleId equals role.Id
                    where role.Name == AppRoles.Admin || role.Name == AppRoles.Coordinator
                        || role.Name == AppRoles.CaseManager
                    select new { user.Id, user.FullName };
        return Ok(await staff.Distinct().OrderBy(row => row.FullName).ToArrayAsync(ct));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        return Ok(new { request.AssignedCaseWorkerId, request.IsEscalated, request.Version, request.Status, request.MergedIntoRequestId });
    }

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Update(int id, WorkflowInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Note))
            return BadRequest(new { message = "A reason is required." });
        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Closed requests cannot be assigned or escalated." });
        if (!request.Version.SequenceEqual(input.Version))
            return Conflict(new { message = "This case changed. Refresh before retrying." });

        if (input.Action == "Assign")
        {
            if (string.IsNullOrWhiteSpace(input.AssignedCaseWorkerId))
                return BadRequest(new { message = "Choose a case staff member." });
            var eligible = await (from membership in db.UserRoles
                                  join role in db.Roles on membership.RoleId equals role.Id
                                  where membership.UserId == input.AssignedCaseWorkerId
                                      && (role.Name == AppRoles.Admin || role.Name == AppRoles.Coordinator
                                          || role.Name == AppRoles.CaseManager)
                                  select membership).AnyAsync(ct);
            if (!eligible) return BadRequest(new { message = "Choose a current case staff member." });
            if (request.AssignedCaseWorkerId == input.AssignedCaseWorkerId)
                return Conflict(new { message = "This staff member is already assigned." });
            request.AssignedCaseWorkerId = input.AssignedCaseWorkerId;
        }
        else if (input.Action == "Escalate")
        {
            if (request.IsEscalated) return Conflict(new { message = "This request is already escalated." });
            request.IsEscalated = true;
        }
        else
        {
            if (!User.InAnyRole("Admin,Coordinator")) return Forbid();
            if (!request.IsEscalated) return Conflict(new { message = "This request is not escalated." });
            request.IsEscalated = false;
        }

        var now = DateTimeOffset.UtcNow;
        request.CaseWorkflowUpdatedAt = now;
        // SQLite integration tests use application-generated versions; SQL Server uses rowversion.
        if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            request.Version = RandomNumberGenerator.GetBytes(8);
        db.CaseWorkflowEvents.Add(new CaseWorkflowEvent
        {
            EmergencyRequestId = id, Action = input.Action, Note = input.Note.Trim(),
            ActorId = User.ActorId(), AssignedCaseWorkerId = request.AssignedCaseWorkerId, OccurredAt = now
        });
        CaseNotices.Add(db, request, input.Action switch
        {
            "Assign" => "Your request has been assigned to a case staff member.",
            "Escalate" => "Your request has been escalated for coordinator attention.",
            _ => "The escalation review for your request has been completed."
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        { return Conflict(new { message = "This case changed. Refresh before retrying." }); }
        return Ok(new { request.AssignedCaseWorkerId, request.IsEscalated, request.Version, request.Status });
    }

    public sealed record WorkflowInput(
        [Required, RegularExpression("^(Assign|Escalate|ResolveEscalation)$")] string Action,
        [Required, StringLength(500, MinimumLength = 1)] string Note,
        [Required, MinLength(1), MaxLength(8)] byte[] Version,
        [StringLength(450)] string? AssignedCaseWorkerId);
}
