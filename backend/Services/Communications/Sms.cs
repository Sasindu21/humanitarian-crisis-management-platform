using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Services.Communications;

public static partial class PhoneNumbers
{
    [GeneratedRegex("^\\+[1-9][0-9]{7,14}$")]
    private static partial Regex E164();

    public static bool IsE164(string? value) => value is not null && E164().IsMatch(value);
}

public sealed class SmsOptions
{
    public const string Section = "Sms";

    /// <summary>"Disabled" (default) or "Twilio".</summary>
    public string Provider { get; set; } = "Disabled";
    public int TimeoutSeconds { get; set; } = 10;
    public TwilioSmsOptions Twilio { get; set; } = new();
}

public sealed class TwilioSmsOptions
{
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromNumber { get; set; } = string.Empty;
}

public interface ISmsSender
{
    string Provider { get; }
    bool IsConfigured { get; }
    Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken);
}

/// <summary>Null object used when no SMS provider is configured; deliveries are recorded as skipped.</summary>
public sealed class DisabledSmsSender : ISmsSender
{
    public string Provider => "Disabled";
    public bool IsConfigured => false;
    public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken) =>
        throw new ChannelSkippedException("NotConfigured");
}

/// <summary>Twilio Programmable Messaging REST API (a Twilio trial account works for development).</summary>
public sealed class TwilioSmsSender(HttpClient http, TwilioSmsOptions options) : ISmsSender
{
    public string Provider => "Twilio";

    public bool IsConfigured =>
        options.AccountSid.StartsWith("AC", StringComparison.Ordinal)
        && options.AuthToken.Length >= 16
        && PhoneNumbers.IsE164(options.FromNumber);

    public async Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new ChannelSkippedException("NotConfigured");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(options.AccountSid)}/Messages.json")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["To"] = phoneNumberE164,
                ["From"] = options.FromNumber,
                ["Body"] = message.Length > 1500 ? message[..1500] : message,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"{options.AccountSid}:{options.AuthToken}")));
        using var response = await http.SendAsync(request, cancellationToken);
        // Client errors (for example an unverified trial recipient) will not succeed on retry.
        if ((int)response.StatusCode is >= 400 and < 500 and not 429)
            throw new ChannelSkippedException($"Rejected{(int)response.StatusCode}");
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>Factory: chooses the SMS provider from configuration.</summary>
public static class SmsSenderFactory
{
    public const string HttpClientName = "sms";

    public static ISmsSender Create(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<SmsOptions>>().Value;
        return options.Provider switch
        {
            "Twilio" => new TwilioSmsSender(
                services.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName), options.Twilio),
            _ => new DisabledSmsSender(),
        };
    }
}
