using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

/// <summary>
/// A domain event stored in the same transaction as the business change that raised it
/// (transactional outbox). A background dispatcher delivers it to subscribers later, so a
/// failed or interrupted delivery can be retried without losing or repeating the event.
/// </summary>
public sealed class OutboxEvent
{
    public int Id { get; set; }

    /// <summary>Stable identity of the event; subscribers use it to ignore repeated deliveries.</summary>
    [MaxLength(120)] public string EventKey { get; set; } = "";

    [MaxLength(60)] public string EventType { get; set; } = "";
    public int? EmergencyRequestId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>Exception type only. Messages may contain personal data and are never stored.</summary>
    [MaxLength(200)] public string? LastError { get; set; }
}
