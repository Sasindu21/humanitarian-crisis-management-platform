using HumanitarianCrisis.Api.Models;

namespace HumanitarianCrisis.Api.Events;

/// <summary>Payload of a notice for the person who submitted an assistance request.</summary>
public sealed record CaseNoticeEvent(int EmergencyRequestId, string UserId, string Message)
{
    public const string EventType = "CaseNotice";
}

/// <summary>
/// Observer contract. Each subscriber reacts to the outbox event types it supports. New
/// reactions (email, SMS, analytics) are added by registering another subscriber, without
/// changing the controllers that raise events.
/// </summary>
public interface IOutboxEventSubscriber
{
    bool CanHandle(string eventType);

    /// <summary>
    /// Must be idempotent: the dispatcher guarantees at-least-once delivery, so the same
    /// event can arrive more than once after a crash or retry.
    /// </summary>
    Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken);
}

public sealed class OutboxOptions
{
    public const string Section = "Outbox";

    /// <summary>Safety-net polling interval; new events also wake the dispatcher immediately.</summary>
    public int PollIntervalMilliseconds { get; set; } = 2000;
    public int BatchSize { get; set; } = 20;
    public int MaxAttempts { get; set; } = 8;
}
