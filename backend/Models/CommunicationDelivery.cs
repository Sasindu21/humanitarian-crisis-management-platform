using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

/// <summary>
/// Ledger of external notification deliveries (email, SMS, browser push). The unique (EventKey, Channel)
/// pair makes channel delivery idempotent when an outbox event is processed more than once.
/// Message bodies and contact details are not stored.
/// </summary>
public class CommunicationDelivery
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string EventKey { get; set; } = string.Empty;

    [Required, RegularExpression("^(Email|Sms|Push)$")]
    [StringLength(10)]
    public string Channel { get; set; } = string.Empty;

    [Required, StringLength(450)]
    public string RecipientUserId { get; set; } = string.Empty;

    public int? EmergencyRequestId { get; set; }

    [Required, RegularExpression("^(Pending|Sent|Skipped|Failed)$")]
    [StringLength(10)]
    public string Status { get; set; } = "Pending";

    /// <summary>Why a delivery was skipped (for example "NotConfigured" or "OptedOut").</summary>
    [StringLength(60)]
    public string? Reason { get; set; }

    [StringLength(30)]
    public string? Provider { get; set; }

    [StringLength(2)]
    public string Language { get; set; } = "en";

    public int Attempts { get; set; }

    /// <summary>Exception type only; never the provider response, which may contain personal data.</summary>
    [StringLength(120)]
    public string? LastError { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}
