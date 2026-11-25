using System.Text.Json;
using HumanitarianCrisis.Api.Controllers;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services.Communications;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class CommunicationAndDecisionSupportTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ApplicationDbContext _db;

    public CommunicationAndDecisionSupportTests()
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

    private sealed class FakeChannel(string name, bool configured = true) : INotificationChannel
    {
        public string Name => name;
        public string Provider => "Fake";
        public bool IsConfigured => configured;
        public int FailuresRemaining { get; set; }
        public List<string> Sent { get; } = [];

        public string? CannotReach(ApplicationUser user) =>
            name == "Sms" ? (user.SmsNotifications ? null : "OptedOut") : (user.EmailNotifications ? null : "OptedOut");

        public Task SendAsync(ApplicationUser user, string subject, string message, CancellationToken cancellationToken)
        {
            if (FailuresRemaining-- > 0) throw new HttpRequestException("provider unavailable");
            Sent.Add($"{subject}|{message}");
            return Task.CompletedTask;
        }
    }

    private async Task<OutboxEvent> SeedAsync(string language = "en", bool email = true, bool sms = true)
    {
        _db.Users.Add(new ApplicationUser
        {
            Id = "requester-1", UserName = "requester@example.invalid", Email = "requester@example.invalid",
            FullName = "Requester", PreferredLanguage = language, EmailNotifications = email, SmsNotifications = sms,
            PhoneNumber = "+94770000000",
        });
        await _db.SaveChangesAsync();
        return new OutboxEvent
        {
            Id = 1, EventKey = "triage-decision:9", EventType = CaseNoticeEvent.EventType, EmergencyRequestId = 9,
            PayloadJson = JsonSerializer.Serialize(new CaseNoticeEvent(9, "requester-1", "A coordinator approved your assistance request.")),
            OccurredAt = DateTimeOffset.UtcNow,
        };
    }

    private ExternalChannelSubscriber Subscriber(params INotificationChannel[] channels) =>
        new(_db, channels, TimeProvider.System, NullLogger<ExternalChannelSubscriber>.Instance);

    [Fact]
    public async Task External_channels_send_once_even_when_the_event_is_processed_repeatedly()
    {
        var outboxEvent = await SeedAsync();
        var email = new FakeChannel("Email");
        var sms = new FakeChannel("Sms");

        await Subscriber(email, sms).HandleAsync(outboxEvent, CancellationToken.None);
        await Subscriber(email, sms).HandleAsync(outboxEvent, CancellationToken.None);

        Assert.Single(email.Sent);
        Assert.Single(sms.Sent);
        Assert.All(_db.CommunicationDeliveries.AsNoTracking(), row => Assert.Equal("Sent", row.Status));
    }

    [Fact]
    public async Task Only_the_failed_channel_is_retried()
    {
        var outboxEvent = await SeedAsync();
        var email = new FakeChannel("Email");
        var sms = new FakeChannel("Sms") { FailuresRemaining = 1 };

        await Assert.ThrowsAsync<InvalidOperationException>(() => Subscriber(email, sms).HandleAsync(outboxEvent, CancellationToken.None));
        var failed = await _db.CommunicationDeliveries.AsNoTracking().SingleAsync(row => row.Channel == "Sms");
        Assert.Equal("Failed", failed.Status);
        Assert.Equal(nameof(HttpRequestException), failed.LastError);

        await Subscriber(email, sms).HandleAsync(outboxEvent, CancellationToken.None);
        Assert.Single(email.Sent);
        Assert.Single(sms.Sent);
        Assert.Equal(2, (await _db.CommunicationDeliveries.AsNoTracking().SingleAsync(row => row.Channel == "Sms")).Attempts);
    }

    [Fact]
    public async Task Unconfigured_or_opted_out_channels_are_recorded_as_skipped_in_the_preferred_language()
    {
        var outboxEvent = await SeedAsync(language: "si", sms: false);
        var email = new FakeChannel("Email");
        var sms = new FakeChannel("Sms");
        var push = new FakeChannel("Email", configured: false);

        await Subscriber(email, sms).HandleAsync(outboxEvent, CancellationToken.None);

        Assert.Contains("ඔබගේ සහාය ඉල්ලීම සම්බන්ධීකාරකයෙකු අනුමත කළේය.", Assert.Single(email.Sent));
        var smsRow = await _db.CommunicationDeliveries.AsNoTracking().SingleAsync(row => row.Channel == "Sms");
        Assert.Equal(("Skipped", "OptedOut", "si"), (smsRow.Status, smsRow.Reason, smsRow.Language));
        Assert.Empty(sms.Sent);
        Assert.False(push.IsConfigured);
    }

    [Fact]
    public async Task Disabled_sms_provider_never_sends()
    {
        var disabled = new DisabledSmsSender();
        Assert.False(disabled.IsConfigured);
        await Assert.ThrowsAsync<ChannelSkippedException>(() => disabled.SendAsync("+94770000000", "x", CancellationToken.None));
        Assert.False(new TwilioSmsSender(new HttpClient(), new TwilioSmsOptions { AccountSid = "bad" }).IsConfigured);
        Assert.True(PhoneNumbers.IsE164("+94771234567"));
        Assert.False(PhoneNumbers.IsE164("0771234567"));
    }

    [Theory]
    [InlineData("A coordinator marked a resource allocation as delivered.", "si", "භාර දෙන ලදී")]
    [InlineData("A coordinator marked a resource allocation as delivered.", "ta", "வழங்கப்பட்டது")]
    [InlineData("A coordinator recorded a shelter placement for 4 people on your request.", "ta", "4 பேருக்கான")]
    [InlineData("A coordinator reserved supplies for your assistance request.", "si", "සැපයුම් වෙන් කළේය")]
    [InlineData("Unrecognised notice text.", "ta", "Unrecognised notice text.")]
    [InlineData("A coordinator approved your assistance request.", "en", "A coordinator approved your assistance request.")]
    public void Notices_are_localised_without_inventing_unknown_translations(string message, string language, string expected) =>
        Assert.Contains(expected, NoticeLocalizer.Localize(message, language));

    [Fact]
    public void Shortage_ranking_orders_competing_requests_by_priority_then_waiting_time()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
        var demand = new[]
        {
            new ShortageRanking.Demand(1, "Water", "litres", "Medium", now.AddHours(-30), 400, "Flood"),
            new ShortageRanking.Demand(2, "Water", "litres", "Critical", now.AddHours(-2), 300, "Flood"),
            new ShortageRanking.Demand(3, "Water", "litres", "Critical", now.AddHours(-5), 300, "Flood"),
            new ShortageRanking.Demand(4, "Food", "packs", "High", now, 10, "Flood"),
            new ShortageRanking.Demand(5, "Food", "packs", "Low", now, 10, "Flood"),
        };
        var stock = new[]
        {
            new ShortageRanking.Stock("WATER", "Drinking water", "", "", "Litres", 500),
            new ShortageRanking.Stock("FOOD", "Food packs", "", "", "packs", 50),
        };

        var group = Assert.Single(ShortageRanking.Rank(demand, stock, now));
        Assert.Equal(("Water", 500m, 1000m, 500m), (group.RequestType, group.Available, group.Demand, group.Shortfall));
        Assert.Equal([3, 2, 1], group.Requests.Select(row => row.RequestId));
        Assert.Equal([300m, 200m, 0m], group.Requests.Select(row => row.ProposedQuantity));
        Assert.Contains("partially covered", group.Requests[1].Rationale);
    }

    [Fact]
    public void Anomaly_detector_explains_bursts_and_unusual_quantities_without_flagging_normal_requests()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
        var history = Enumerable.Range(10, 6)
            .Select(id => new AnomalyDetector.RequestFacts(id, $"other-{id}", "Food", "packs", 10, "Medium", now.AddDays(-2), 1))
            .ToList();
        var normal = new AnomalyDetector.RequestFacts(1, "user-a", "Food", "packs", 12, "Medium", now, 1);
        Assert.Empty(AnomalyDetector.Evaluate(normal, [.. history, normal], now.AddDays(-90)));

        var burst = Enumerable.Range(20, 3)
            .Select(id => new AnomalyDetector.RequestFacts(id, "user-b", "Food", "packs", 10, "High", now.AddHours(-id + 20), id))
            .ToList();
        var large = new AnomalyDetector.RequestFacts(30, "user-b", "Food", "packs", 500, "Critical", now, 99);
        var signals = AnomalyDetector.Evaluate(large, [.. history, .. burst, large], now.AddMinutes(-20));
        Assert.Equal(["RequestBurst", "LocationSpread", "NewAccountCritical", "UnusualQuantity"], signals.Select(row => row.Code));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("-12.5", "-12.5")]
    [InlineData("Colombo, Western", "\"Colombo, Western\"")]
    [InlineData("Plain", "Plain")]
    public void Csv_values_are_quoted_and_formula_injection_is_neutralised(string value, string expected) =>
        Assert.Equal(expected, ReportsController.Escape(value));
}
