using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Models;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Publishes "case notice" domain events. The event is written to the outbox inside the
/// caller's unit of work, so it is committed atomically with the business change and
/// delivered asynchronously by <see cref="OutboxDispatcher"/>.
/// </summary>
internal static class CaseNotices
{
    /// <param name="eventKey">
    /// A deterministic key for events that can only happen once (for example a final triage
    /// decision). When omitted, a unique key is generated for this occurrence.
    /// </param>
    public static void Add(ApplicationDbContext db, EmergencyRequest request, string message, string? eventKey = null)
    {
        if (request.RequesterUserId is not { Length: > 0 } userId)
            return;

        db.OutboxEvents.Add(new OutboxEvent
        {
            EventKey = eventKey ?? $"case-notice:{Guid.NewGuid():N}",
            EventType = CaseNoticeEvent.EventType,
            EmergencyRequestId = request.Id,
            PayloadJson = JsonSerializer.Serialize(new CaseNoticeEvent(request.Id, userId, message)),
            OccurredAt = DateTimeOffset.UtcNow
        });
    }
}
