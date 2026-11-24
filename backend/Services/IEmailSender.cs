namespace HumanitarianCrisis.Api.Services;

public interface IEmailSender
{
    Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default);
}
