using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Services.Communications;

/// <summary>
/// VAPID configuration for the Web Push protocol (RFC 8030, RFC 8291, RFC 8292). The private key is
/// a secret: supply it through user secrets or the environment (Push__PrivateKey), never appsettings.
/// </summary>
public sealed class PushOptions
{
    public const string Section = "Push";

    /// <summary>Contact for push services: "mailto:operations@example.org" or an https URL.</summary>
    public string Subject { get; set; } = string.Empty;
    /// <summary>Uncompressed P-256 public key, base64url (65 bytes).</summary>
    public string PublicKey { get; set; } = string.Empty;
    /// <summary>P-256 private scalar, base64url (32 bytes).</summary>
    public string PrivateKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
    /// <summary>How long a push service keeps an undelivered notice for an offline device.</summary>
    public int TimeToLiveSeconds { get; set; } = 86400;
    public int MaxSubscriptionsPerUser { get; set; } = 10;
    /// <summary>
    /// Push-service hosts the server will contact. Restricting them stops a client from making the
    /// server send requests to arbitrary URLs (SSRF). Entries starting with "." match subdomains.
    /// </summary>
    public string[] AllowedEndpointHosts { get; set; } =
    [
        "fcm.googleapis.com",                // Chrome, Android, Opera, Samsung Internet
        "updates.push.services.mozilla.com", // Firefox
        "web.push.apple.com",                // Safari (macOS 13+, iOS 16.4+ home-screen apps)
        ".notify.windows.com",               // Microsoft Edge (Windows Push Notification Services)
    ];

    public bool IsConfigured =>
        IsValidSubject(Subject) && WebPushKeys.IsPublicKey(PublicKey) && WebPushKeys.IsPrivateKey(PrivateKey);

    public static bool IsValidSubject(string? subject) =>
        subject is not null
        && (subject.StartsWith("mailto:", StringComparison.Ordinal) && subject.Length > 10 && subject.Contains('@')
            || Uri.TryCreate(subject, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
}

public static class WebPushKeys
{
    public static byte[]? Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 200) return null;
        var base64 = value.Trim().Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        try { return Convert.FromBase64String(base64); }
        catch (FormatException) { return null; }
    }

    /// <summary>An uncompressed P-256 point: 0x04 followed by the 32-byte X and Y coordinates.</summary>
    public static bool IsPublicKey(string? value) => Decode(value) is { Length: 65 } bytes && bytes[0] == 0x04;
    public static bool IsPrivateKey(string? value) => Decode(value) is { Length: 32 };
    public static bool IsAuthSecret(string? value) => Decode(value) is { Length: 16 };

    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Creates a VAPID key pair. Used by scripts and tests; the server never generates keys itself.</summary>
    public static (string PublicKey, string PrivateKey) Generate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var publicKey = new byte[65];
        publicKey[0] = 0x04;
        parameters.Q.X!.CopyTo(publicKey, 1);
        parameters.Q.Y!.CopyTo(publicKey, 33);
        var result = (Encode(publicKey), Encode(parameters.D!));
        CryptographicOperations.ZeroMemory(parameters.D);
        return result;
    }

    public static string HashEndpoint(string endpoint) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
}

/// <summary>Validates a browser subscription before it is stored.</summary>
public static class PushSubscriptionPolicy
{
    public static string? Validate(string? endpoint, string? p256dh, string? auth, PushOptions options)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Length > 2048
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
            return "The push endpoint must be an https URL issued by a browser push service.";
        if (!IsAllowedHost(uri.IdnHost, options.AllowedEndpointHosts))
            return "This browser's push service is not supported.";
        if (!WebPushKeys.IsPublicKey(p256dh))
            return "The subscription's p256dh key is invalid.";
        if (!WebPushKeys.IsAuthSecret(auth))
            return "The subscription's auth secret is invalid.";
        return null;
    }

    public static bool IsAllowedHost(string host, IEnumerable<string> allowed) =>
        allowed.Any(entry => entry.StartsWith('.')
            ? host.EndsWith(entry, StringComparison.OrdinalIgnoreCase) && host.Length > entry.Length
            : string.Equals(host, entry, StringComparison.OrdinalIgnoreCase));
}

public enum PushOutcome
{
    Delivered,
    /// <summary>404/410: the subscription expired or was revoked; remove it.</summary>
    Gone,
    /// <summary>Other 4xx: this message will never be accepted; do not retry.</summary>
    Rejected,
    /// <summary>Timeout, 429 or 5xx: retry later.</summary>
    Transient,
}

public sealed record PushPayload(string Title, string Body, string Url, string Tag, string Lang);

/// <summary>Sends one encrypted message to one subscription. Abstracted so tests need no push service.</summary>
public interface IWebPushSender
{
    Task<PushOutcome> SendAsync(WebPushSubscription subscription, PushPayload payload, CancellationToken cancellationToken);
}

public sealed class VapidWebPushSender(IHttpClientFactory httpClients, IOptions<PushOptions> options,
    ILogger<VapidWebPushSender> logger) : IWebPushSender
{
    public const string HttpClientName = "web-push";

    public async Task<PushOutcome> SendAsync(WebPushSubscription subscription, PushPayload payload,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        // Re-check at send time in case the allow-list changed after the subscription was stored.
        if (PushSubscriptionPolicy.Validate(subscription.Endpoint, subscription.P256dh, subscription.Auth, settings) is not null)
            return PushOutcome.Rejected;

        using var authentication = new VapidAuthentication(settings.PublicKey, settings.PrivateKey)
        {
            Subject = settings.Subject,
        };
        var client = new PushServiceClient(httpClients.CreateClient(HttpClientName))
        {
            DefaultAuthentication = authentication,
            DefaultAuthenticationScheme = VapidAuthenticationScheme.Vapid,
            AutoRetryAfter = false,
        };
        var target = new PushSubscription { Endpoint = subscription.Endpoint };
        target.SetKey(PushEncryptionKeyName.P256DH, subscription.P256dh);
        target.SetKey(PushEncryptionKeyName.Auth, subscription.Auth);
        var message = new PushMessage(JsonSerializer.Serialize(payload, JsonSerializerOptions.Web))
        {
            TimeToLive = Math.Clamp(settings.TimeToLiveSeconds, 60, 2419200),
            Urgency = PushMessageUrgency.High,
            // Topic lets the push service replace an undelivered older notice for the same request.
            Topic = payload.Tag,
        };
        try
        {
            await client.RequestPushMessageDeliveryAsync(target, message, cancellationToken);
            return PushOutcome.Delivered;
        }
        catch (PushServiceClientException exception)
        {
            var status = (int)exception.StatusCode;
            logger.LogInformation("Push service returned {StatusCode} for subscription {SubscriptionId}.",
                status, subscription.Id);
            return exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone ? PushOutcome.Gone
                : status is 429 or >= 500 ? PushOutcome.Transient
                : PushOutcome.Rejected;
        }
        catch (HttpRequestException)
        {
            return PushOutcome.Transient;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return PushOutcome.Transient; // HttpClient timeout
        }
    }
}

/// <summary>
/// Strategy for browser push. Consent is explicit: a person has a subscription only after granting
/// the browser permission and pressing "Turn on" in their profile. Delivers to every device the
/// person subscribed, removes expired subscriptions, and asks the outbox to retry only when no
/// device received the notice and at least one failure was temporary.
/// </summary>
public sealed class PushNotificationChannel(ApplicationDbContext db, IWebPushSender sender,
    IOptions<PushOptions> options, TimeProvider clock) : INotificationChannel
{
    public string Name => "Push";
    public string Provider => "WebPush";
    public bool IsConfigured => options.Value.IsConfigured;

    public string? CannotReach(ApplicationUser user) => null;

    public async Task SendAsync(ApplicationUser user, string subject, string message, CancellationToken cancellationToken)
    {
        var subscriptions = await db.WebPushSubscriptions
            .Where(row => row.UserId == user.Id).OrderBy(row => row.Id).ToListAsync(cancellationToken);
        if (subscriptions.Count == 0) throw new ChannelSkippedException("NoSubscription");

        var payload = BuildPayload(user, subject, message, "case-notice");
        var outcome = await DeliverAsync(db, sender, subscriptions, payload, clock, cancellationToken);
        if (outcome.Delivered > 0) return;
        if (outcome.Transient > 0) throw new HttpRequestException("No device accepted the push notice; retrying later.");
        throw new ChannelSkippedException(outcome.Gone > 0 ? "SubscriptionExpired" : "Rejected");
    }

    public static PushPayload BuildPayload(ApplicationUser user, string subject, string message, string tag)
    {
        var language = user.PreferredLanguage is "si" or "ta" ? user.PreferredLanguage : "en";
        return new PushPayload(Truncate(subject, 120), Truncate(message, 600), "/", tag, language);
    }

    public static async Task<(int Delivered, int Gone, int Rejected, int Transient)> DeliverAsync(
        ApplicationDbContext db, IWebPushSender sender, IReadOnlyList<WebPushSubscription> subscriptions,
        PushPayload payload, TimeProvider clock, CancellationToken cancellationToken)
    {
        int delivered = 0, gone = 0, rejected = 0, transient = 0;
        foreach (var subscription in subscriptions)
        {
            switch (await sender.SendAsync(subscription, payload, cancellationToken))
            {
                case PushOutcome.Delivered:
                    delivered++;
                    subscription.LastSuccessAt = clock.GetUtcNow();
                    subscription.ConsecutiveFailures = 0;
                    break;
                case PushOutcome.Gone:
                    gone++;
                    db.WebPushSubscriptions.Remove(subscription);
                    break;
                case PushOutcome.Rejected:
                    rejected++;
                    subscription.ConsecutiveFailures++;
                    break;
                default:
                    transient++;
                    subscription.ConsecutiveFailures++;
                    break;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return (delivered, gone, rejected, transient);
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..(length - 1)] + "…";
}
