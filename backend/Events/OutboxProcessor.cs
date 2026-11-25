using HumanitarianCrisis.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Events;

/// <summary>
/// Delivers pending outbox events to every matching subscriber. A failed delivery is kept,
/// retried with exponential back-off, and abandoned after <see cref="OutboxOptions.MaxAttempts"/>
/// so one bad event cannot block the queue.
/// </summary>
public sealed class OutboxProcessor(
    ApplicationDbContext db,
    IEnumerable<IOutboxEventSubscriber> subscribers,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger)
{
    /// <returns>The number of events delivered successfully in this pass.</returns>
    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        // SQLite cannot compare DateTimeOffset values in SQL, so the back-off filter runs in memory.
        var candidates = await db.OutboxEvents
            .Where(row => row.ProcessedAt == null && row.Attempts < settings.MaxAttempts)
            .OrderBy(row => row.Id)
            .Take(settings.BatchSize * 4)
            .ToListAsync(cancellationToken);
        var due = candidates.Where(row => row.NextAttemptAt is null || row.NextAttemptAt <= now)
            .Take(settings.BatchSize).ToList();

        var delivered = 0;
        foreach (var outboxEvent in due)
        {
            try
            {
                foreach (var subscriber in subscribers.Where(row => row.CanHandle(outboxEvent.EventType)))
                    await subscriber.HandleAsync(outboxEvent, cancellationToken);
                outboxEvent.ProcessedAt = clock.GetUtcNow();
                outboxEvent.LastError = null;
                delivered++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                outboxEvent.Attempts++;
                outboxEvent.LastError = exception.GetType().Name;
                outboxEvent.NextAttemptAt = now + TimeSpan.FromSeconds(Math.Min(300, Math.Pow(2, outboxEvent.Attempts)));
                // Exception messages can contain personal data; log identifiers only.
                logger.LogWarning("Outbox event {EventId} ({EventType}) failed on attempt {Attempt}; it will be retried.",
                    outboxEvent.Id, outboxEvent.EventType, outboxEvent.Attempts);
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        return delivered;
    }
}
