using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Events;

/// <summary>
/// Observer that delivers case notices through the external channels (email, SMS) the
/// requester has opted into, in their preferred language.
/// Duplicate prevention: a delivery row is claimed (unique EventKey + Channel) before sending.
/// A channel already Sent, Skipped or in flight (Pending) is never sent again; only Failed
/// channels are retried when the outbox re-processes the event.
/// </summary>
public sealed class ExternalChannelSubscriber(
    ApplicationDbContext db,
    IEnumerable<INotificationChannel> channels,
    TimeProvider clock,
    ILogger<ExternalChannelSubscriber> logger) : IOutboxEventSubscriber
{
    public bool CanHandle(string eventType) => eventType == CaseNoticeEvent.EventType;

    public async Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        var notice = JsonSerializer.Deserialize<CaseNoticeEvent>(outboxEvent.PayloadJson)
            ?? throw new InvalidOperationException("The case notice payload is empty.");
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == notice.UserId, cancellationToken);
        if (user is null) return;

        var language = user.PreferredLanguage is "si" or "ta" ? user.PreferredLanguage : "en";
        var message = NoticeLocalizer.Localize(notice.Message, language);
        var subject = language switch
        {
            "si" => $"රැකවරණ: සහාය ඉල්ලීම #{notice.EmergencyRequestId} පිළිබඳ යාවත්කාලීන කිරීමක්",
            "ta" => $"Rakawarana: உதவிக் கோரிக்கை #{notice.EmergencyRequestId} பற்றிய புதுப்பிப்பு",
            _ => $"Rakawarana: update on assistance request #{notice.EmergencyRequestId}",
        };

        Exception? retryable = null;
        foreach (var channel in channels)
        {
            var delivery = await ClaimAsync(outboxEvent, notice, channel, language, cancellationToken);
            if (delivery is null) continue;

            var skip = !channel.IsConfigured ? "NotConfigured" : channel.CannotReach(user);
            if (skip is not null)
            {
                await CompleteAsync(delivery, "Skipped", skip, cancellationToken);
                continue;
            }

            delivery.Attempts++;
            try
            {
                await channel.SendAsync(user, subject, message, cancellationToken);
                delivery.SentAt = clock.GetUtcNow();
                await CompleteAsync(delivery, "Sent", null, cancellationToken);
            }
            catch (ChannelSkippedException skipped)
            {
                await CompleteAsync(delivery, "Skipped", skipped.Reason, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                delivery.LastError = exception.GetType().Name;
                await CompleteAsync(delivery, "Failed", null, cancellationToken);
                logger.LogWarning("{Channel} delivery {DeliveryId} failed on attempt {Attempt}; the outbox will retry.",
                    channel.Name, delivery.Id, delivery.Attempts);
                retryable ??= exception;
            }
        }
        if (retryable is not null)
            throw new InvalidOperationException("At least one notification channel failed.", retryable);
    }

    /// <returns>The delivery to attempt, or null when this channel must not be sent again.</returns>
    private async Task<CommunicationDelivery?> ClaimAsync(OutboxEvent outboxEvent, CaseNoticeEvent notice,
        INotificationChannel channel, string language, CancellationToken cancellationToken)
    {
        var existing = await db.CommunicationDeliveries
            .SingleOrDefaultAsync(row => row.EventKey == outboxEvent.EventKey && row.Channel == channel.Name, cancellationToken);
        if (existing is not null)
            return existing.Status == "Failed" ? existing : null;

        var delivery = new CommunicationDelivery
        {
            EventKey = outboxEvent.EventKey,
            Channel = channel.Name,
            RecipientUserId = notice.UserId,
            EmergencyRequestId = notice.EmergencyRequestId,
            Provider = channel.Provider,
            Language = language,
            Status = "Pending",
            CreatedAt = clock.GetUtcNow(),
        };
        db.CommunicationDeliveries.Add(delivery);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return delivery;
        }
        catch (DbUpdateException)
        {
            // Another dispatcher claimed this channel first.
            db.Entry(delivery).State = EntityState.Detached;
            return null;
        }
    }

    private async Task CompleteAsync(CommunicationDelivery delivery, string status, string? reason, CancellationToken cancellationToken)
    {
        delivery.Status = status;
        delivery.Reason = reason;
        await db.SaveChangesAsync(cancellationToken);
    }
}
