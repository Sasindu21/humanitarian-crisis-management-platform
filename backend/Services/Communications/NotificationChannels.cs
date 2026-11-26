using HumanitarianCrisis.Api.Models;

namespace HumanitarianCrisis.Api.Services.Communications;

/// <summary>A channel cannot deliver (not configured, opted out, rejected); recorded as skipped and not retried.</summary>
public sealed class ChannelSkippedException(string reason) : Exception(reason)
{
    public string Reason { get; } = reason;
}

/// <summary>
/// Strategy for one external notification channel. The subscriber iterates every registered
/// channel, so adding push notifications later means registering another implementation.
/// </summary>
public interface INotificationChannel
{
    /// <summary>"Email" or "Sms"; stored on the delivery ledger.</summary>
    string Name { get; }
    string Provider { get; }
    bool IsConfigured { get; }

    /// <summary>Returns a skip reason when the user has not opted in or has no usable contact.</summary>
    string? CannotReach(ApplicationUser user);

    /// <summary>Throws on transient failure so the outbox retries with back-off.</summary>
    Task SendAsync(ApplicationUser user, string subject, string message, CancellationToken cancellationToken);
}

public sealed class EmailNotificationChannel(IEmailSender sender, IConfiguration configuration) : INotificationChannel
{
    public string Name => "Email";
    public string Provider => "SMTP";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(configuration["Email:Smtp:Host"])
        && !string.IsNullOrWhiteSpace(configuration["Email:Smtp:Username"])
        && !string.IsNullOrWhiteSpace(configuration["Email:Smtp:Password"])
        && !string.IsNullOrWhiteSpace(configuration["Email:Smtp:Sender"]);

    public string? CannotReach(ApplicationUser user) =>
        !user.EmailNotifications ? "OptedOut"
        : string.IsNullOrWhiteSpace(user.Email) ? "NoContact"
        : null;

    public Task SendAsync(ApplicationUser user, string subject, string message, CancellationToken cancellationToken) =>
        sender.SendEmailAsync(user.Email!, subject, message, cancellationToken);
}

public sealed class SmsNotificationChannel(ISmsSender sender) : INotificationChannel
{
    public string Name => "Sms";
    public string Provider => sender.Provider;
    public bool IsConfigured => sender.IsConfigured;

    public string? CannotReach(ApplicationUser user) =>
        !user.SmsNotifications ? "OptedOut"
        : !PhoneNumbers.IsE164(user.PhoneNumber) ? "NoContact"
        : null;

    public Task SendAsync(ApplicationUser user, string subject, string message, CancellationToken cancellationToken) =>
        sender.SendAsync(user.PhoneNumber!, $"Rakawarana: {message}", cancellationToken);
}
