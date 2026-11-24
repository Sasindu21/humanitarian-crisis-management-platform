using System.Text;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController, AllowAnonymous]
[Route("api/auth")]
[RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PasswordRecoveryController(
    UserManager<ApplicationUser> users,
    PasswordResetQueue queue,
    IOptions<PasswordResetOptions> options) : ControllerBase
{
    public const string ForgotMessage = "If an account matches that email, a password reset link will be sent.";
    public const string InvalidLinkMessage = "The reset link is invalid or expired. Request a new link.";

    [HttpPost("forgot-password"), EnableRateLimiting("password-forgot")]
    public IActionResult ForgotPassword(ForgotPasswordRequest request)
    {
        // Identical status/body for unknown accounts, cooldowns, full queues and mail failures.
        if (!string.IsNullOrWhiteSpace(options.Value.FrontendOrigin)) queue.TryEnqueue(request.Email);
        return Ok(new { message = ForgotMessage });
    }

    [HttpPost("reset-password"), EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        string token;
        try
        {
            if (request.Token.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
                return BadRequest(new { message = InvalidLinkMessage });
            var decoded = WebEncoders.Base64UrlDecode(request.Token);
            // Reject invalid UTF-8 and noncanonical encodings before asking Identity to validate.
            token = new UTF8Encoding(false, true).GetString(decoded);
            if (WebEncoders.Base64UrlEncode(decoded) != request.Token)
                return BadRequest(new { message = InvalidLinkMessage });
        }
        catch (Exception error) when (error is FormatException or DecoderFallbackException)
        {
            return BadRequest(new { message = InvalidLinkMessage });
        }

        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return BadRequest(new { message = InvalidLinkMessage });

        // Identity verifies purpose, timestamp, user and security stamp, then changes the hash/stamp
        // atomically with its optimistic concurrency check. A consumed link cannot be replayed.
        var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            var passwordFailure = result.Errors.Any(error => error.Code.StartsWith("Password", StringComparison.Ordinal));
            return BadRequest(new { message = passwordFailure
                ? "Use at least 8 characters with uppercase, lowercase, a number and a symbol."
                : InvalidLinkMessage });
        }

        return Ok(new { message = "Password reset successfully. Please sign in." });
    }
}
