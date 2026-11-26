using System.Text;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Services;

public sealed class PasswordResetEmailWorker(
    PasswordResetQueue queue,
    IServiceScopeFactory scopes,
    IOptions<PasswordResetOptions> options,
    ILogger<PasswordResetEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var origin = options.Value.FrontendOrigin;
        if (string.IsNullOrWhiteSpace(origin))
            logger.LogWarning("Password recovery is disabled until PasswordReset:FrontendOrigin and SMTP are configured.");

        try
        {
            await foreach (var email in queue.ReadAllAsync(stoppingToken))
            {
                if (string.IsNullOrWhiteSpace(origin)) continue;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                    var user = await users.FindByEmailAsync(email);
                    if (user is null || !await users.HasPasswordAsync(user)) continue;

                    var token = await users.GeneratePasswordResetTokenAsync(user);
                    var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                    // Only server configuration can choose the origin. Never trust Host or a supplied return URL.
                    // A fragment avoids sending the credential to HTTP access logs or Referer headers.
                    var link = new Uri(new Uri(origin), "/reset-password").AbsoluteUri
                        + "#email=" + Uri.EscapeDataString(user.Email!) + "&token=" + encoded;
                    var body = "A password reset was requested for your Rakawarana account.\n\n"
                        + link + "\n\nThis link expires in 30 minutes and can be used once. "
                        + "If you did not request this, you can ignore this email. Your password has not changed.";
                    await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendEmailAsync(
                        user.Email!, "Reset your Rakawarana password", body, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception)
                {
                    // SMTP errors can contain credentials, addresses or links; never log exception details.
                    logger.LogWarning("Password reset email could not be delivered. Check SMTP configuration and availability.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
