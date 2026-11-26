using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/staff-roles")]
public sealed class StaffRolesController(UserManager<ApplicationUser> users, ApplicationDbContext db, TimeProvider clock,
    ILogger<StaffRolesController> logger) : ControllerBase
{
    public const string GrantablePattern =
        "^(Coordinator|CaseManager|LogisticsManager|ShelterAdministrator|VolunteerCoordinator|FundingOfficer|PartnerOfficer|Volunteer)$";

    [HttpGet("roles")]
    [EndpointSummary("List application roles and which ones an administrator may grant")]
    public IActionResult Roles() => Ok(new { roles = AppRoles.All, grantable = AppRoles.Grantable });

    [HttpGet]
    [EndpointSummary("Search registered accounts and their roles")]
    public async Task<IActionResult> Accounts([FromQuery, StringLength(256)] string? search, CancellationToken ct)
    {
        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(user => user.NormalizedEmail!.Contains(term) || user.FullName.ToUpper().Contains(term));
        }
        var accounts = await query.OrderBy(user => user.Email).Take(50)
            .Select(user => new { user.Id, user.FullName, user.Email, user.CreatedAt, user.DeactivatedAt })
            .ToListAsync(ct);
        var result = new List<object>(accounts.Count);
        foreach (var account in accounts)
        {
            var entity = await users.FindByIdAsync(account.Id);
            var roles = entity is null ? [] : (await users.GetRolesAsync(entity)).Order().ToArray();
            result.Add(new { account.Id, account.FullName, account.Email, account.CreatedAt, account.DeactivatedAt, Roles = roles });
        }
        return Ok(result);
    }

    [HttpPost]
    [EndpointSummary("Grant a non-administrator role to a registered account")]
    public async Task<IActionResult> Grant(StaffRoleInput input)
    {
        var account = await users.FindByEmailAsync(input.Email.Trim());
        if (account is null) return NotFound(new { message = "No registered account matches that email." });
        if (await users.IsInRoleAsync(account, input.Role)) return NoContent();
        var result = await users.AddToRoleAsync(account, input.Role);
        if (!result.Succeeded)
            return Conflict(new { message = "The account role has changed. Refresh before retrying." });
        await AuditAsync("RoleGranted", account.Id, input.Role);
        logger.LogInformation("Administrator {ActorId} granted {Role} to account {AccountId}.",
            User.ActorId(), input.Role, account.Id);
        return NoContent();
    }

    [HttpDelete]
    [EndpointSummary("Revoke a non-administrator role and end the account's existing sessions")]
    public async Task<IActionResult> Revoke(StaffRoleInput input)
    {
        var account = await users.FindByEmailAsync(input.Email.Trim());
        if (account is null) return NotFound(new { message = "No registered account matches that email." });
        if (!await users.IsInRoleAsync(account, input.Role)) return NoContent();
        var result = await users.RemoveFromRoleAsync(account, input.Role);
        if (!result.Succeeded)
            return Conflict(new { message = "The account role has changed. Refresh before retrying." });
        // Tokens carry the security stamp, so rotating it invalidates sessions that still hold the revoked role.
        await users.UpdateSecurityStampAsync(account);
        await AuditAsync("RoleRevoked", account.Id, input.Role);
        logger.LogInformation("Administrator {ActorId} revoked {Role} from account {AccountId}.",
            User.ActorId(), input.Role, account.Id);
        return NoContent();
    }

    [HttpPost("deactivate")]
    [EndpointSummary("Suspend an account without deleting it and end its sessions (administrators cannot be suspended here)")]
    public async Task<IActionResult> Deactivate(AccountStatusInput input)
    {
        var account = await users.FindByEmailAsync(input.Email.Trim());
        if (account is null) return NotFound(new { message = "No registered account matches that email." });
        if (account.Id == User.ActorId())
            return Conflict(new { message = "You cannot deactivate your own account." });
        if (await users.IsInRoleAsync(account, AppRoles.Admin))
            return Conflict(new { message = "Administrator accounts cannot be deactivated here." });
        if (account.DeactivatedAt is not null) return NoContent();

        account.DeactivatedAt = clock.GetUtcNow();
        var result = await users.UpdateAsync(account);
        if (!result.Succeeded)
            return Conflict(new { message = "The account changed. Refresh before retrying." });
        // Rotating the stamp ends every existing session immediately.
        await users.UpdateSecurityStampAsync(account);
        await AuditAsync("AccountDeactivated", account.Id, input.Reason?.Trim());
        logger.LogInformation("Administrator {ActorId} deactivated account {AccountId}.", User.ActorId(), account.Id);
        return NoContent();
    }

    [HttpPost("reactivate")]
    [EndpointSummary("Restore a suspended account; the person signs in with their existing password")]
    public async Task<IActionResult> Reactivate(AccountStatusInput input)
    {
        var account = await users.FindByEmailAsync(input.Email.Trim());
        if (account is null) return NotFound(new { message = "No registered account matches that email." });
        if (account.DeactivatedAt is null) return NoContent();

        account.DeactivatedAt = null;
        var result = await users.UpdateAsync(account);
        if (!result.Succeeded)
            return Conflict(new { message = "The account changed. Refresh before retrying." });
        await AuditAsync("AccountReactivated", account.Id, input.Reason?.Trim());
        logger.LogInformation("Administrator {ActorId} reactivated account {AccountId}.", User.ActorId(), account.Id);
        return NoContent();
    }

    [HttpGet("audit")]
    [EndpointSummary("Most recent administrative account actions (role changes, deactivation, reactivation)")]
    public async Task<IActionResult> Audit([FromQuery, Range(1, 200)] int take = 100, CancellationToken ct = default)
    {
        var rows = await db.AdministrativeAuditEvents.AsNoTracking()
            .OrderByDescending(row => row.Id).Take(take)
            .Select(row => new
            {
                row.Id, row.Action, row.Detail, row.OccurredAt,
                Actor = db.Users.Where(user => user.Id == row.ActorUserId).Select(user => user.Email).FirstOrDefault(),
                Subject = db.Users.Where(user => user.Id == row.SubjectUserId).Select(user => user.Email).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    private async Task AuditAsync(string action, string subjectUserId, string? detail)
    {
        db.AdministrativeAuditEvents.Add(new AdministrativeAuditEvent
        {
            Action = action, ActorUserId = User.ActorId(), SubjectUserId = subjectUserId,
            Detail = string.IsNullOrWhiteSpace(detail) ? null : detail, OccurredAt = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync();
    }

    public sealed record AccountStatusInput(
        [Required, EmailAddress, StringLength(256)] string Email,
        [StringLength(300)] string? Reason);

    public sealed record StaffRoleInput(
        [Required, EmailAddress, StringLength(256)] string Email,
        [Required, RegularExpression(GrantablePattern)] string Role);
}
