using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;
using HumanitarianCrisis.Api.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class SmtpEmailSenderTests
{
    [Theory]
    [InlineData("Host")]
    [InlineData("Username")]
    [InlineData("Password")]
    [InlineData("Sender")]
    public async Task Incomplete_configuration_is_rejected_without_attempting_delivery(string missing)
    {
        var settings = Settings();
        settings.Remove("Email:Smtp:" + missing);
        var sender = Sender(settings);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(sender));
        Assert.Equal("Email service is not configured.", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public async Task Invalid_port_is_rejected_before_opening_a_connection(int port)
    {
        var sender = Sender(Settings(port));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(sender));
        Assert.Equal("Email service is not configured.", error.Message);
    }

    [Fact]
    public async Task Caller_cancellation_interrupts_a_stalled_smtp_connection()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var sender = Sender(Settings(port));
        using var cancellation = new CancellationTokenSource();
        var accept = listener.AcceptTcpClientAsync();
        var send = SendAsync(sender, cancellation.Token);
        // The server accepts but never sends a greeting. No external SMTP is used.
        using var peer = await accept.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await send.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Server_without_starttls_never_receives_authentication_or_message()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var settings = Settings(port);
        var received = new List<string>();
        var server = Task.Run(async () =>
        {
            using var peer = await listener.AcceptTcpClientAsync(deadline.Token);
            using var stream = peer.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            await using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true)
            {
                AutoFlush = true,
                NewLine = "\r\n"
            };
            await writer.WriteLineAsync("220 local-test ESMTP");
            while (await reader.ReadLineAsync(deadline.Token) is { } line)
            {
                received.Add(line);
                if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase))
                {
                    // Deliberately advertise AUTH while withholding STARTTLS.
                    // A downgrade must fail before the client sends credentials.
                    await writer.WriteLineAsync("250-local-test");
                    await writer.WriteLineAsync("250-AUTH LOGIN PLAIN");
                    await writer.WriteLineAsync("250 SIZE 1048576");
                }
                else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("221 closing");
                    break;
                }
                else
                {
                    await writer.WriteLineAsync("500 unexpected command");
                }
            }
        }, deadline.Token);

        await Assert.ThrowsAsync<SmtpException>(async () =>
            await SendAsync(Sender(settings), deadline.Token));
        await server.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Contains(received, line => line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(received, line => line.StartsWith("AUTH", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(received, line => line.StartsWith("MAIL FROM", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(received, line => line.Contains(settings["Email:Smtp:Password"]!, StringComparison.Ordinal));
        Assert.DoesNotContain(received, line => line.Contains(settings["Email:Smtp:Username"]!, StringComparison.Ordinal));
    }

    private static Dictionary<string, string?> Settings(int port = 587) => new()
    {
        ["Email:Smtp:Host"] = "127.0.0.1",
        ["Email:Smtp:Port"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["Email:Smtp:Username"] = "smtp-fixture@example.invalid",
        ["Email:Smtp:Password"] = new string('p', 16),
        ["Email:Smtp:Sender"] = "smtp-fixture@example.invalid"
    };

    private static SmtpEmailSender Sender(Dictionary<string, string?> settings) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

    private static Task SendAsync(SmtpEmailSender sender, CancellationToken token = default) =>
        sender.SendEmailAsync("recipient@example.invalid", "Test subject", "Synthetic test body", token);
}
