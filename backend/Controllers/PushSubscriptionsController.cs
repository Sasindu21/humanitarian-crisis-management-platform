using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>
/// Browser push subscriptions for the signed-in person. A subscription is only ever created by the
/// person's own browser after they grant notification permission, and it only ever receives that
/// person's own notices. Endpoints are never returned by the API.
/// </summary>
[ApiController]
[Authorize]
[Route("api/push")]
public sealed class PushSubscriptionsController(
    ApplicationDbContext db,
    IOptions<PushOptions> options,
    IWebPushSender sender,
    UserManager<ApplicationUser> users,
    TimeProvider clock) : ControllerBase
{
    [HttpGet("config")]
    [EndpointSummary("Whether browser push is available and the VAPID public key to subscribe with")]
    public IActionResult Config() => Ok(new
    {
        enabled = options.Value.IsConfigured,
        publicKey = options.Value.IsConfigured ? options.Value.PublicKey : null,
    });

    [HttpGet("subscriptions")]
    [EndpointSummary("Count the devices on which the signed-in person turned on push notifications")]
    public async Task<IActionResult> Devices(CancellationToken ct) =>
        Ok(new { devices = await db.WebPushSubscriptions.CountAsync(row => row.UserId == User.ActorId(), ct) });

    [HttpPost("subscriptions")]
    [EnableRateLimiting("push-subscriptions")]
    [EndpointSummary("Register this browser for push notifications (idempotent)")]
    public async Task<IActionResult> Subscribe(SubscriptionInput input, CancellationToken ct)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
            return Conflict(new { message = "Push notifications are not configured on this server." });
        var problem = PushSubscriptionPolicy.Validate(input.Endpoint, input.Keys?.P256dh, input.Keys?.Auth, settings);
        if (problem is not null)
        {
            ModelState.AddModelError("endpoint", problem);
            return ValidationProblem(ModelState);
        }

        var userId = User.ActorId();
        var hash = WebPushKeys.HashEndpoint(input.Endpoint);
        var subscription = await db.WebPushSubscriptions.SingleOrDefaultAsync(row => row.EndpointHash == hash, ct);
        if (subscription is null)
        {
            subscription = new WebPushSubscription { EndpointHash = hash, CreatedAt = clock.GetUtcNow() };
            db.WebPushSubscriptions.Add(subscription);
        }
        // The browser that holds this endpoint now belongs to the signed-in person (for example a
        // shared device after someone else signed out), so notices follow the current account.
        subscription.UserId = userId;
        subscription.Endpoint = input.Endpoint;
        subscription.P256dh = input.Keys!.P256dh!;
        subscription.Auth = input.Keys.Auth!;
        subscription.ConsecutiveFailures = 0;

        var others = await db.WebPushSubscriptions
            .Where(row => row.UserId == userId && row.EndpointHash != hash)
            // Keep the most recently registered devices; older ones beyond the limit are dropped.
            .OrderByDescending(row => row.Id).Skip(Math.Max(settings.MaxSubscriptionsPerUser - 1, 0))
            .ToListAsync(ct);
        db.WebPushSubscriptions.RemoveRange(others);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "This device was registered at the same time. Try again." });
        }
        return Ok(new { devices = await db.WebPushSubscriptions.CountAsync(row => row.UserId == userId, ct) });
    }

    [HttpDelete("subscriptions")]
    [EndpointSummary("Turn off push notifications for this browser")]
    public async Task<IActionResult> Unsubscribe(UnsubscribeInput input, CancellationToken ct)
    {
        var hash = WebPushKeys.HashEndpoint(input.Endpoint);
        var userId = User.ActorId();
        // Only the owner's row is removed; a missing row is still 204 so endpoints cannot be probed.
        await db.WebPushSubscriptions.Where(row => row.EndpointHash == hash && row.UserId == userId)
            .ExecuteDeleteAsync(ct);
        return NoContent();
    }

    [HttpPost("test")]
    [EnableRateLimiting("push-test")]
    [EndpointSummary("Send a test notification to the signed-in person's own devices")]
    public async Task<IActionResult> Test(CancellationToken ct)
    {
        if (!options.Value.IsConfigured)
            return Conflict(new { message = "Push notifications are not configured on this server." });
        var user = await users.FindByIdAsync(User.ActorId());
        if (user is null) return Unauthorized();
        var subscriptions = await db.WebPushSubscriptions.Where(row => row.UserId == user.Id).ToListAsync(ct);
        if (subscriptions.Count == 0)
            return Conflict(new { message = "Turn on push notifications on this device first." });

        var (title, body) = user.PreferredLanguage switch
        {
            "si" => ("රැකවරණ පරීක්ෂණ දැනුම්දීම", "මෙම උපාංගයට රැකවරණ දැනුම්දීම් ලැබේ."),
            "ta" => ("Rakawarana சோதனை அறிவிப்பு", "இந்தச் சாதனம் Rakawarana அறிவிப்புகளைப் பெறும்."),
            _ => ("Rakawarana test notification", "This device will receive Rakawarana notifications."),
        };
        var payload = PushNotificationChannel.BuildPayload(user, title, body, "push-test");
        var outcome = await PushNotificationChannel.DeliverAsync(db, sender, subscriptions, payload, clock, ct);
        return Ok(new { outcome.Delivered, outcome.Gone, outcome.Rejected, outcome.Transient });
    }

    public sealed record SubscriptionKeys([Required, StringLength(100)] string? P256dh, [Required, StringLength(50)] string? Auth);

    public sealed record SubscriptionInput(
        [Required, StringLength(2048)] string Endpoint,
        [Required] SubscriptionKeys? Keys);

    public sealed record UnsubscribeInput([Required, StringLength(2048)] string Endpoint);
}
