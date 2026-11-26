using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

/// <summary>
/// A browser push subscription that a signed-in person created after granting notification
/// permission on one of their devices. The endpoint is a capability URL issued by the browser's
/// push service; it is stored only to deliver that person's own notices and is never returned by
/// the API. Payloads are end-to-end encrypted with the p256dh/auth keys (RFC 8291).
/// </summary>
public class WebPushSubscription
{
    public int Id { get; set; }

    [Required, StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required, StringLength(2048)]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>SHA-256 of the endpoint (hex). Unique, because the endpoint is too long to index.</summary>
    [Required, StringLength(64)]
    public string EndpointHash { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string P256dh { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Auth { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public int ConsecutiveFailures { get; set; }
}
