using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/staff-roles")]
public sealed class StaffRolesController(UserManager<ApplicationUser> users, ILogger<StaffRolesController> logger) : ControllerBase
{
    [HttpPost]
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

    public sealed record StaffRoleInput(
        [Required, EmailAddress, StringLength(256)] string Email,
        [Required, RegularExpression("^(Coordinator|Volunteer)$")] string Role);
}
