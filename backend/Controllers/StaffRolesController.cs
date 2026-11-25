using System.ComponentModel.DataAnnotations;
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
public sealed class StaffRolesController(UserManager<ApplicationUser> users, ILogger<StaffRolesController> logger) : ControllerBase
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
            .Select(user => new { user.Id, user.FullName, user.Email, user.CreatedAt })
            .ToListAsync(ct);
        var result = new List<object>(accounts.Count);
        foreach (var account in accounts)
        {
            var entity = await users.FindByIdAsync(account.Id);
            var roles = entity is null ? [] : (await users.GetRolesAsync(entity)).Order().ToArray();
            result.Add(new { account.Id, account.FullName, account.Email, account.CreatedAt, Roles = roles });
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
        logger.LogInformation("Administrator {ActorId} revoked {Role} from account {AccountId}.",
            User.ActorId(), input.Role, account.Id);
        return NoContent();
    }

    public sealed record StaffRoleInput(
        [Required, EmailAddress, StringLength(256)] string Email,
        [Required, RegularExpression(GrantablePattern)] string Role);
}
