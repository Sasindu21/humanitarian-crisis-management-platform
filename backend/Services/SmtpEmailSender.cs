using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace HumanitarianCrisis.Api.Services;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;

    public SmtpEmailSender(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        var host = _configuration["Email:Smtp:Host"];
        var username = _configuration["Email:Smtp:Username"];
        var password = _configuration["Email:Smtp:Password"];
        var sender = _configuration["Email:Smtp:Sender"];
        var port = _configuration.GetValue<int>(
            "Email:Smtp:Port", 587);

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(sender) ||
            port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                "Email service is not configured.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(sender, "Rakawarana"),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };

        message.To.Add(new MailAddress(recipient));

        using var client = new SmtpClient(host, port)
        {
            // EnableSsl requires STARTTLS; never send credentials without TLS.
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(
                username, password)
        };

        // SmtpClient.Timeout does not bound asynchronous sends.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await client.SendMailAsync(
            message, timeout.Token);
    }
}
