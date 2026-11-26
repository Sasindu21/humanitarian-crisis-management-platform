using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Self-service household/individual profile and communication preferences.</summary>
[ApiController]
[Authorize]
[Route("api/account")]
public sealed class AccountController(UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("profile")]
    [EndpointSummary("Get the signed-in person's profile and notification preferences")]
    public async Task<IActionResult> Profile()
    {
        var user = await users.FindByIdAsync(User.ActorId());
        return user is null ? Unauthorized() : Ok(ToResponse(user));
    }

    [HttpPut("profile")]
    [EndpointSummary("Update profile, preferred language and email/SMS opt-in")]
    public async Task<IActionResult> Update(AccountProfileInput input)
    {
        var user = await users.FindByIdAsync(User.ActorId());
        if (user is null) return Unauthorized();

        var phone = string.IsNullOrWhiteSpace(input.PhoneNumber) ? null : input.PhoneNumber.Trim();
        if (phone is not null && !PhoneNumbers.IsE164(phone))
            return ValidationProblem(new ValidationProblemDictionary("phoneNumber",
                "Enter the phone number in international format, for example +94771234567."));
        if (input.SmsNotifications && phone is null)
            return ValidationProblem(new ValidationProblemDictionary("smsNotifications",
                "Add a phone number before turning on SMS notifications."));

        user.FullName = input.FullName.Trim();
        user.PreferredLanguage = input.PreferredLanguage;
        user.EmailNotifications = input.EmailNotifications;
        user.SmsNotifications = input.SmsNotifications;
        user.HouseholdSize = input.HouseholdSize;
        user.AccessibilityNeeds = string.IsNullOrWhiteSpace(input.AccessibilityNeeds) ? null : input.AccessibilityNeeds.Trim();
        if (!string.Equals(user.PhoneNumber, phone, StringComparison.Ordinal))
        {
            user.PhoneNumber = phone;
            user.PhoneNumberConfirmed = false;
        }
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return Conflict(new { message = "The profile changed. Refresh before retrying." });
        return Ok(ToResponse(user));
    }

    private static object ToResponse(ApplicationUser user) => new
    {
        user.FullName,
        user.Email,
        user.PhoneNumber,
        user.PreferredLanguage,
        user.EmailNotifications,
        user.SmsNotifications,
        user.HouseholdSize,
        user.AccessibilityNeeds,
    };

    public sealed record AccountProfileInput(
        [Required, StringLength(150, MinimumLength = 2)] string FullName,
        [Required, RegularExpression("^(en|si|ta)$")] string PreferredLanguage,
        [StringLength(16)] string? PhoneNumber,
        bool EmailNotifications,
        bool SmsNotifications,
        [Range(1, 50)] int? HouseholdSize,
        [StringLength(300)] string? AccessibilityNeeds);

    private sealed class ValidationProblemDictionary : Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary
    {
        public ValidationProblemDictionary(string key, string message) => AddModelError(key, message);
    }
}
