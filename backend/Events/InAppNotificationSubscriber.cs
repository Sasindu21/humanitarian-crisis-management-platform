using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Events;

/// <summary>
/// Turns case-notice events into in-app notifications. The unique EventKey on
/// CaseNotification makes delivery idempotent: processing the same event twice
/// still produces exactly one notification.
/// </summary>
public sealed class InAppNotificationSubscriber(ApplicationDbContext db) : IOutboxEventSubscriber
{
    public bool CanHandle(string eventType) => eventType == CaseNoticeEvent.EventType;

    public async Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        if (await AlreadyDeliveredAsync(outboxEvent.EventKey, cancellationToken))
            return;

        var notice = JsonSerializer.Deserialize<CaseNoticeEvent>(outboxEvent.PayloadJson)
            ?? throw new InvalidOperationException("The case notice payload is empty.");
        var notification = new CaseNotification
        {
            EventKey = outboxEvent.EventKey,
            EmergencyRequestId = notice.EmergencyRequestId,
            UserId = notice.UserId,
            Message = notice.Message,
            CreatedAt = outboxEvent.OccurredAt
        };
        db.CaseNotifications.Add(notification);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another dispatcher stored the same event first (unique EventKey). Detach only our
            // row so the dispatcher's tracked outbox event is preserved.
            db.Entry(notification).State = EntityState.Detached;
            if (!await AlreadyDeliveredAsync(outboxEvent.EventKey, cancellationToken))
                throw;
        }
    }

    private Task<bool> AlreadyDeliveredAsync(string eventKey, CancellationToken cancellationToken) =>
        db.CaseNotifications.AsNoTracking().AnyAsync(row => row.EventKey == eventKey, cancellationToken);
}
