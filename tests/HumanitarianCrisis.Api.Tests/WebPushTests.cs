using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class WebPushTests : IDisposable
{
    private const string FcmEndpoint = "https://fcm.googleapis.com/fcm/send/synthetic-device-1";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ApplicationDbContext _db;
    private static readonly (string PublicKey, string PrivateKey) Vapid = WebPushKeys.Generate();

    public WebPushTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static PushOptions ConfiguredOptions() => new()
    {
        Subject = "mailto:operations@example.invalid", PublicKey = Vapid.PublicKey, PrivateKey = Vapid.PrivateKey,
    };

    /// <summary>A browser-side key pair, as PushManager.subscribe() would create.</summary>
    private sealed class BrowserKeys : IDisposable
    {
        public ECDiffieHellman Key { get; } = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        public byte[] Auth { get; } = RandomNumberGenerator.GetBytes(16);

        public byte[] PublicKey
        {
            get
            {
                var q = Key.ExportParameters(false).Q;
                return [0x04, .. q.X!, .. q.Y!];
            }
        }

        public string P256dh => WebPushKeys.Encode(PublicKey);
        public string AuthText => WebPushKeys.Encode(Auth);
        public void Dispose() => Key.Dispose();
    }

    [Fact]
    public void Generated_vapid_keys_have_the_formats_push_services_require()
    {
        Assert.True(WebPushKeys.IsPublicKey(Vapid.PublicKey));
        Assert.True(WebPushKeys.IsPrivateKey(Vapid.PrivateKey));
        Assert.True(ConfiguredOptions().IsConfigured);
        Assert.False(new PushOptions { PublicKey = Vapid.PublicKey, PrivateKey = Vapid.PrivateKey }.IsConfigured);
        Assert.False(new PushOptions { Subject = "operations@example.invalid", PublicKey = Vapid.PublicKey, PrivateKey = Vapid.PrivateKey }.IsConfigured);
        Assert.False(new PushOptions { Subject = "http://example.invalid", PublicKey = Vapid.PublicKey, PrivateKey = Vapid.PrivateKey }.IsConfigured);
        Assert.False(new PushOptions { Subject = "mailto:a@example.invalid", PublicKey = Vapid.PrivateKey, PrivateKey = Vapid.PublicKey }.IsConfigured);
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", null)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", null)]
    [InlineData("https://web.push.apple.com/abc", null)]
    [InlineData("https://wns2-par02p.notify.windows.com/w/?token=abc", null)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", "https URL")]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/abc", "https URL")]
    [InlineData("https://user:pass@fcm.googleapis.com/fcm/send/abc", "https URL")]
    [InlineData("https://169.254.169.254/latest/meta-data", "not supported")]
    [InlineData("https://localhost/admin", "not supported")]
    [InlineData("https://notify.windows.com.attacker.example/x", "not supported")]
    [InlineData("https://notify.windows.com/x", "not supported")]
    [InlineData("not a url", "https URL")]
    public void Subscription_endpoints_are_restricted_to_browser_push_services(string endpoint, string? problem)
    {
        using var browser = new BrowserKeys();
        var result = PushSubscriptionPolicy.Validate(endpoint, browser.P256dh, browser.AuthText, ConfiguredOptions());
        if (problem is null) Assert.Null(result);
        else Assert.Contains(problem, result);
    }

    [Fact]
    public void Subscription_keys_are_validated()
    {
        using var browser = new BrowserKeys();
        var options = ConfiguredOptions();
        Assert.Contains("p256dh", PushSubscriptionPolicy.Validate(FcmEndpoint, "short", browser.AuthText, options));
        Assert.Contains("p256dh", PushSubscriptionPolicy.Validate(FcmEndpoint, Vapid.PrivateKey, browser.AuthText, options));
        Assert.Contains("auth", PushSubscriptionPolicy.Validate(FcmEndpoint, browser.P256dh, browser.P256dh, options));
    }

    private sealed class CapturingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public byte[] Body { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(status);
        }
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static VapidWebPushSender RealSender(HttpMessageHandler handler) =>
        new(new SingleClientFactory(handler), Options.Create(ConfiguredOptions()), NullLogger<VapidWebPushSender>.Instance);

    [Fact]
    public async Task Real_sender_encrypts_the_payload_end_to_end_and_signs_with_vapid()
    {
        using var browser = new BrowserKeys();
        var handler = new CapturingHandler(HttpStatusCode.Created);
        var subscription = new WebPushSubscription { Id = 1, Endpoint = FcmEndpoint, P256dh = browser.P256dh, Auth = browser.AuthText };
        var payload = new PushPayload("HUMANAID: update on assistance request #9", "A coordinator approved your assistance request.", "/", "case-notice", "en");

        Assert.Equal(PushOutcome.Delivered, await RealSender(handler).SendAsync(subscription, payload, CancellationToken.None));

        var request = handler.Request!;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(FcmEndpoint, request.RequestUri!.ToString());
        Assert.Equal("aes128gcm", Assert.Single(request.Content!.Headers.ContentEncoding));
        Assert.Equal("high", Assert.Single(request.Headers.GetValues("Urgency")));
        Assert.Equal("case-notice", Assert.Single(request.Headers.GetValues("Topic")));
        Assert.True(int.Parse(Assert.Single(request.Headers.GetValues("TTL"))) > 0);
        Assert.Equal("vapid", request.Headers.Authorization!.Scheme);
        Assert.Contains($"k={Vapid.PublicKey}", request.Headers.Authorization.Parameter);
        // The ciphertext must not reveal the notice to the push service.
        Assert.DoesNotContain("coordinator", Encoding.UTF8.GetString(handler.Body), StringComparison.OrdinalIgnoreCase);

        var decrypted = JsonSerializer.Deserialize<PushPayload>(DecryptAes128Gcm(handler.Body, browser), JsonSerializerOptions.Web);
        Assert.Equal(payload, decrypted);
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone, PushOutcome.Gone)]
    [InlineData(HttpStatusCode.NotFound, PushOutcome.Gone)]
    [InlineData(HttpStatusCode.TooManyRequests, PushOutcome.Transient)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PushOutcome.Transient)]
    [InlineData(HttpStatusCode.BadRequest, PushOutcome.Rejected)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, PushOutcome.Rejected)]
    public async Task Push_service_responses_are_classified(HttpStatusCode status, PushOutcome expected)
    {
        using var browser = new BrowserKeys();
        var subscription = new WebPushSubscription { Id = 1, Endpoint = FcmEndpoint, P256dh = browser.P256dh, Auth = browser.AuthText };
        var outcome = await RealSender(new CapturingHandler(status))
            .SendAsync(subscription, new PushPayload("t", "b", "/", "x", "en"), CancellationToken.None);
        Assert.Equal(expected, outcome);
    }

    [Fact]
    public async Task Real_sender_refuses_a_stored_endpoint_that_is_no_longer_allowed()
    {
        using var browser = new BrowserKeys();
        var handler = new CapturingHandler(HttpStatusCode.Created);
        var subscription = new WebPushSubscription { Id = 1, Endpoint = "https://169.254.169.254/x", P256dh = browser.P256dh, Auth = browser.AuthText };
        Assert.Equal(PushOutcome.Rejected, await RealSender(handler).SendAsync(subscription, new PushPayload("t", "b", "/", "x", "en"), CancellationToken.None));
        Assert.Null(handler.Request);
    }

    private sealed class FakeSender : IWebPushSender
    {
        public Queue<PushOutcome> Outcomes { get; } = new();
        public List<(string Endpoint, PushPayload Payload)> Sent { get; } = [];

        public Task<PushOutcome> SendAsync(WebPushSubscription subscription, PushPayload payload, CancellationToken cancellationToken)
        {
            var outcome = Outcomes.Count > 0 ? Outcomes.Dequeue() : PushOutcome.Delivered;
            if (outcome == PushOutcome.Delivered) Sent.Add((subscription.Endpoint, payload));
            return Task.FromResult(outcome);
        }
    }

    private async Task<OutboxEvent> SeedNoticeAsync(int devices, string language = "ta")
    {
        _db.Users.Add(new ApplicationUser
        {
            Id = "requester-1", UserName = "requester@example.invalid", Email = "requester@example.invalid",
            FullName = "Requester", PreferredLanguage = language,
        });
        for (var index = 1; index <= devices; index++)
        {
            var endpoint = $"{FcmEndpoint}-{index}";
            _db.WebPushSubscriptions.Add(new WebPushSubscription
            {
                UserId = "requester-1", Endpoint = endpoint, EndpointHash = WebPushKeys.HashEndpoint(endpoint),
                P256dh = "p", Auth = "a", CreatedAt = DateTimeOffset.UtcNow,
            });
        }
        await _db.SaveChangesAsync();
        return new OutboxEvent
        {
            Id = 1, EventKey = "triage-decision:9", EventType = CaseNoticeEvent.EventType, EmergencyRequestId = 9,
            PayloadJson = JsonSerializer.Serialize(new CaseNoticeEvent(9, "requester-1", "A coordinator approved your assistance request.")),
            OccurredAt = DateTimeOffset.UtcNow,
        };
    }

    private ExternalChannelSubscriber Subscriber(FakeSender sender, bool configured = true) =>
        new(_db, [new PushNotificationChannel(_db, sender, Options.Create(configured ? ConfiguredOptions() : new PushOptions()), TimeProvider.System)],
            TimeProvider.System, NullLogger<ExternalChannelSubscriber>.Instance);

    private Task<CommunicationDelivery> PushDeliveryAsync() =>
        _db.CommunicationDeliveries.AsNoTracking().SingleAsync(row => row.Channel == "Push");

    [Fact]
    public async Task Push_reaches_every_device_once_in_the_preferred_language_even_when_reprocessed()
    {
        var notice = await SeedNoticeAsync(devices: 2);
        var sender = new FakeSender();

        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);
        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);

        Assert.Equal(2, sender.Sent.Count);
        Assert.All(sender.Sent, sent =>
        {
            Assert.Equal("ta", sent.Payload.Lang);
            Assert.Contains("#9", sent.Payload.Title);
            Assert.Matches("[஀-௿]", sent.Payload.Body);
            Assert.Equal("/", sent.Payload.Url);
        });
        var delivery = await PushDeliveryAsync();
        Assert.Equal(("Sent", "WebPush", 1), (delivery.Status, delivery.Provider, delivery.Attempts));
    }

    [Fact]
    public async Task People_without_a_subscription_or_an_unconfigured_server_are_skipped()
    {
        var notice = await SeedNoticeAsync(devices: 0);
        await Subscriber(new FakeSender()).HandleAsync(notice, CancellationToken.None);
        var delivery = await PushDeliveryAsync();
        Assert.Equal(("Skipped", "NoSubscription"), (delivery.Status, delivery.Reason));

        _db.CommunicationDeliveries.RemoveRange(_db.CommunicationDeliveries);
        await _db.SaveChangesAsync();
        var sender = new FakeSender();
        await Subscriber(sender, configured: false).HandleAsync(notice, CancellationToken.None);
        Assert.Equal(("Skipped", "NotConfigured"), ((await PushDeliveryAsync()).Status, (await PushDeliveryAsync()).Reason));
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Expired_subscriptions_are_removed_and_never_retried()
    {
        var notice = await SeedNoticeAsync(devices: 1);
        var sender = new FakeSender();
        sender.Outcomes.Enqueue(PushOutcome.Gone);

        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);

        Assert.Empty(_db.WebPushSubscriptions.AsNoTracking());
        var delivery = await PushDeliveryAsync();
        Assert.Equal(("Skipped", "SubscriptionExpired"), (delivery.Status, delivery.Reason));
    }

    [Fact]
    public async Task Temporary_push_service_failure_is_retried_by_the_outbox()
    {
        var notice = await SeedNoticeAsync(devices: 1);
        var sender = new FakeSender();
        sender.Outcomes.Enqueue(PushOutcome.Transient);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Subscriber(sender).HandleAsync(notice, CancellationToken.None));
        Assert.Equal("Failed", (await PushDeliveryAsync()).Status);

        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);
        Assert.Single(sender.Sent);
        var delivery = await PushDeliveryAsync();
        Assert.Equal(("Sent", 2), (delivery.Status, delivery.Attempts));
    }

    [Fact]
    public async Task A_device_that_received_the_notice_is_not_sent_it_again_when_another_device_fails()
    {
        var notice = await SeedNoticeAsync(devices: 2);
        var sender = new FakeSender();
        sender.Outcomes.Enqueue(PushOutcome.Delivered);
        sender.Outcomes.Enqueue(PushOutcome.Transient);

        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);
        await Subscriber(sender).HandleAsync(notice, CancellationToken.None);

        Assert.Single(sender.Sent);
        Assert.Equal("Sent", (await PushDeliveryAsync()).Status);
    }

    // ---------------------------------------------------------------- HTTP API

    private const string Password = "PushTests7!";

    private static RecoveryApplication App(FakeSender sender, bool configured = true) => new(
        extraSettings: configured
            ? new Dictionary<string, string>
            {
                ["Push__Subject"] = "mailto:operations@example.invalid",
                ["Push__PublicKey"] = Vapid.PublicKey,
                ["Push__PrivateKey"] = Vapid.PrivateKey,
            }
            : null,
        configureServices: services =>
        {
            services.RemoveAll<IWebPushSender>();
            services.AddSingleton<IWebPushSender>(sender);
        });

    private static async Task<AuthenticationHeaderValue> LoginAsync(RecoveryApplication app, HttpClient client, string email, string? role = null)
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FullName = "Synthetic push user", PreferredLanguage = "si" };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        AuthenticationHeaderValue? bearer, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = bearer;
        return await client.SendAsync(request);
    }

    private static object Subscription(BrowserKeys browser, string endpoint = FcmEndpoint) =>
        new { endpoint, expirationTime = (object?)null, keys = new { p256dh = browser.P256dh, auth = browser.AuthText } };

    [Fact]
    public async Task Push_endpoints_require_sign_in()
    {
        var sender = new FakeSender();
        using var app = App(sender);
        using var client = app.Client();
        foreach (var (method, path) in new[] { (HttpMethod.Get, "/api/push/config"), (HttpMethod.Get, "/api/push/subscriptions"),
                     (HttpMethod.Post, "/api/push/subscriptions"), (HttpMethod.Delete, "/api/push/subscriptions"), (HttpMethod.Post, "/api/push/test") })
        {
            using var response = await SendAsync(client, method, path, null, new { endpoint = FcmEndpoint });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Unconfigured_server_reports_push_disabled_and_refuses_subscriptions()
    {
        using var app = App(new FakeSender(), configured: false);
        using var client = app.Client();
        var bearer = await LoginAsync(app, client, "citizen@example.invalid");
        using var browser = new BrowserKeys();

        using (var config = await SendAsync(client, HttpMethod.Get, "/api/push/config", bearer))
        {
            using var body = JsonDocument.Parse(await config.Content.ReadAsStringAsync());
            Assert.False(body.RootElement.GetProperty("enabled").GetBoolean());
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("publicKey").ValueKind);
        }
        using var subscribe = await SendAsync(client, HttpMethod.Post, "/api/push/subscriptions", bearer, Subscription(browser));
        Assert.Equal(HttpStatusCode.Conflict, subscribe.StatusCode);
    }

    [Fact]
    public async Task Citizens_subscribe_idempotently_test_their_own_devices_and_cannot_remove_other_peoples_subscriptions()
    {
        var sender = new FakeSender();
        using var app = App(sender);
        using var client = app.Client();
        var citizen = await LoginAsync(app, client, "citizen@example.invalid");
        var other = await LoginAsync(app, client, "other@example.invalid", AppRoles.Coordinator);
        using var browser = new BrowserKeys();

        using (var config = await SendAsync(client, HttpMethod.Get, "/api/push/config", citizen))
        {
            using var body = JsonDocument.Parse(await config.Content.ReadAsStringAsync());
            Assert.True(body.RootElement.GetProperty("enabled").GetBoolean());
            Assert.Equal(Vapid.PublicKey, body.RootElement.GetProperty("publicKey").GetString());
            Assert.DoesNotContain(Vapid.PrivateKey, body.RootElement.GetRawText());
        }

        using (var invalid = await SendAsync(client, HttpMethod.Post, "/api/push/subscriptions", citizen,
                   Subscription(browser, "https://169.254.169.254/latest")))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var subscribe = await SendAsync(client, HttpMethod.Post, "/api/push/subscriptions", citizen, Subscription(browser));
            var text = await subscribe.Content.ReadAsStringAsync();
            Assert.True(subscribe.StatusCode == HttpStatusCode.OK, $"{(int)subscribe.StatusCode}: {text}");
            Assert.DoesNotContain("fcm.googleapis.com", text);
            Assert.Equal(1, JsonDocument.Parse(text).RootElement.GetProperty("devices").GetInt32());
        }

        // Someone else cannot remove the citizen's device (still 204, so endpoints cannot be probed).
        using (var foreign = await SendAsync(client, HttpMethod.Delete, "/api/push/subscriptions", other, new { endpoint = FcmEndpoint }))
            Assert.Equal(HttpStatusCode.NoContent, foreign.StatusCode);
        await using (var scope = app.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().WebPushSubscriptions.CountAsync());

        using (var test = await SendAsync(client, HttpMethod.Post, "/api/push/test", citizen))
        {
            Assert.Equal(HttpStatusCode.OK, test.StatusCode);
            using var body = JsonDocument.Parse(await test.Content.ReadAsStringAsync());
            Assert.Equal(1, body.RootElement.GetProperty("delivered").GetInt32());
        }
        var (endpoint, payload) = Assert.Single(sender.Sent);
        Assert.Equal(FcmEndpoint, endpoint);
        Assert.Equal("si", payload.Lang);
        Assert.Matches("[඀-෿]", payload.Body);

        using (var otherTest = await SendAsync(client, HttpMethod.Post, "/api/push/test", other))
            Assert.Equal(HttpStatusCode.Conflict, otherTest.StatusCode);

        using (var remove = await SendAsync(client, HttpMethod.Delete, "/api/push/subscriptions", citizen, new { endpoint = FcmEndpoint }))
            Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        using (var devices = await SendAsync(client, HttpMethod.Get, "/api/push/subscriptions", citizen))
            Assert.Equal(0, JsonDocument.Parse(await devices.Content.ReadAsStringAsync()).RootElement.GetProperty("devices").GetInt32());
    }

    [Fact]
    public async Task A_shared_browser_follows_the_account_that_signed_in_last()
    {
        using var app = App(new FakeSender());
        using var client = app.Client();
        var first = await LoginAsync(app, client, "first@example.invalid");
        var second = await LoginAsync(app, client, "second@example.invalid");
        using var browser = new BrowserKeys();

        (await SendAsync(client, HttpMethod.Post, "/api/push/subscriptions", first, Subscription(browser))).Dispose();
        (await SendAsync(client, HttpMethod.Post, "/api/push/subscriptions", second, Subscription(browser))).Dispose();

        using var firstDevices = await SendAsync(client, HttpMethod.Get, "/api/push/subscriptions", first);
        using var secondDevices = await SendAsync(client, HttpMethod.Get, "/api/push/subscriptions", second);
        Assert.Equal(0, JsonDocument.Parse(await firstDevices.Content.ReadAsStringAsync()).RootElement.GetProperty("devices").GetInt32());
        Assert.Equal(1, JsonDocument.Parse(await secondDevices.Content.ReadAsStringAsync()).RootElement.GetProperty("devices").GetInt32());
    }

    [Fact]
    public async Task Partial_push_configuration_fails_fast_at_startup()
    {
        using var app = new RecoveryApplication(extraSettings: new Dictionary<string, string>
        {
            ["Push__Subject"] = "mailto:operations@example.invalid",
            ["Push__PublicKey"] = "",
            ["Push__PrivateKey"] = Vapid.PrivateKey,
        });
        var exception = Assert.ThrowsAny<Exception>(() => app.Client());
        Assert.Contains("Push is partially configured", exception.ToString());
    }

    /// <summary>RFC 8291 / RFC 8188 decryption, performed the way a browser does.</summary>
    private static byte[] DecryptAes128Gcm(byte[] body, BrowserKeys browser)
    {
        var salt = body[..16];
        var recordSize = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(16, 4));
        int idLength = body[20];
        var serverPublic = body[21..(21 + idLength)];
        var ciphertext = body[(21 + idLength)..];
        Assert.Equal(65, idLength);
        Assert.True(ciphertext.Length <= recordSize);

        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = serverPublic[1..33], Y = serverPublic[33..65] },
        });
        var sharedSecret = browser.Key.DeriveRawSecretAgreement(server.PublicKey);
        byte[] keyInfo = [.. "WebPush: info\0"u8, .. browser.PublicKey, .. serverPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, sharedSecret, 32, browser.Auth, keyInfo);
        var contentKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());

        var plaintext = new byte[ciphertext.Length - 16];
        using (var aes = new AesGcm(contentKey, 16))
            aes.Decrypt(nonce, ciphertext[..^16], ciphertext[^16..], plaintext);
        var end = Array.LastIndexOf(plaintext, (byte)0x02); // last-record padding delimiter
        Assert.True(end >= 0);
        return plaintext[..end];
    }
}
