using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Services;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Http;

namespace HumanitarianCrisis.Api;

// Test-only support for tests/e2e/e2e-api.mjs. It is registered only when BOTH
// ASPNETCORE_ENVIRONMENT=E2E and Testing:E2E=true are set (see Program.cs), so Production and
// Development never load it. Adapted from IsumDilhara/humanitarian-crisis-management-platform-2026.
public static partial class E2eTestSafety
{
    // Local SQL Server only: the default instance or a named instance on this machine.
    private static readonly HashSet<string> LocalServerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost", ".", "(local)", "127.0.0.1",
    };
    private static readonly HashSet<string> ForbiddenDatabases = new(StringComparer.OrdinalIgnoreCase)
    {
        "HumanitarianCrisisDB",
        "HumanitarianCrisisDB_Test",
        "HUMANAID_E2E_20261127_01",
    };

    [GeneratedRegex("^HUMANAID_E2E_(FINAL_)?\\d{8}_\\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex DisposableDatabaseName();

    public static bool IsDisposableDatabaseName(string? name) =>
        name is not null && DisposableDatabaseName().IsMatch(name) && !ForbiddenDatabases.Contains(name);

    public static void ValidateConnectionString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("E2E mode requires an explicit disposable connection string.");
        SqlConnectionStringBuilder builder;
        try { builder = new SqlConnectionStringBuilder(value); }
        catch (ArgumentException) { throw new InvalidOperationException("E2E mode requires a valid SQL Server connection string."); }

        var server = builder.DataSource.Split('\\', 2)[0].Trim();
        if (!LocalServerNames.Contains(server))
            throw new InvalidOperationException("E2E mode only runs against a SQL Server instance on this machine.");
        if (!IsDisposableDatabaseName(builder.InitialCatalog))
            throw new InvalidOperationException("E2E mode only runs against a disposable HUMANAID_E2E_<yyyymmdd>_<nn> database.");
    }

    public static Uri ValidateCaptureEndpoint(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !uri.IsLoopback
            || uri.Scheme != Uri.UriSchemeHttp
            || uri.AbsolutePath != "/capture"
            || uri.Query.Length != 0
            || uri.Fragment.Length != 0
            || uri.UserInfo.Length != 0)
        {
            throw new InvalidOperationException("E2E notification capture must use an HTTP loopback /capture endpoint.");
        }

        return uri;
    }
}

public sealed class E2eLoopbackOnlyHttpMessageHandler : DelegatingHandler
{
    private static long _blockedRequests;
    public static long BlockedRequests => Interlocked.Read(ref _blockedRequests);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not { IsLoopback: true })
        {
            Interlocked.Increment(ref _blockedRequests);
            throw new HttpRequestException("E2E mode blocks non-loopback HTTP requests.");
        }

        return base.SendAsync(request, cancellationToken);
    }
}

public sealed class E2eLoopbackOnlyHttpMessageHandlerBuilderFilter : IHttpMessageHandlerBuilderFilter
{
    public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next) =>
        builder =>
        {
            next(builder);
            switch (builder.PrimaryHandler)
            {
                case HttpClientHandler clientHandler:
                    clientHandler.AllowAutoRedirect = false;
                    break;
                case SocketsHttpHandler socketsHandler:
                    socketsHandler.AllowAutoRedirect = false;
                    break;
                default:
                    throw new InvalidOperationException("E2E mode requires a redirect-disabled HTTP client handler.");
            }

            builder.AdditionalHandlers.Insert(0, new E2eLoopbackOnlyHttpMessageHandler());
        };
}

public sealed class E2eCapturingNotificationSender(IHttpClientFactory clients, IConfiguration configuration)
    : IEmailSender, ISmsSender, IWebPushSender
{
    public string Provider => "E2E-Capture-Only";
    public bool IsConfigured => true;

    public Task SendEmailAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default) =>
        CaptureAsync(new CapturedNotification("Email", recipient, subject, body), cancellationToken);

    public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken) =>
        CaptureAsync(new CapturedNotification("Sms", phoneNumberE164, null, message), cancellationToken);

    public async Task<PushOutcome> SendAsync(WebPushSubscription subscription, PushPayload payload, CancellationToken cancellationToken)
    {
        await CaptureAsync(new CapturedNotification("Push", subscription.Endpoint, payload.Title, payload.Body), cancellationToken);
        return PushOutcome.Delivered;
    }

    private async Task CaptureAsync(CapturedNotification notification, CancellationToken cancellationToken)
    {
        var endpoint = E2eTestSafety.ValidateCaptureEndpoint(configuration["Testing:CaptureUri"]);
        using var response = await clients.CreateClient("e2e-notification-capture")
            .PostAsJsonAsync(endpoint, notification, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private sealed record CapturedNotification(string Channel, string Recipient, string? Subject, string Message);
}
