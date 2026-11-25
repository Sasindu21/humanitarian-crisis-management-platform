using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Operations.Triage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class NotificationOutboxTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ApplicationDbContext _db;

    public NotificationOutboxTests()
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

    private OutboxProcessor Processor(params IOutboxEventSubscriber[] subscribers) =>
        new(_db, subscribers.Length == 0 ? [new InAppNotificationSubscriber(_db)] : subscribers,
            TimeProvider.System, Options.Create(new OutboxOptions()), NullLogger<OutboxProcessor>.Instance);

    private static EmergencyRequest Request() => new() { Id = 42, RequesterUserId = "requester-1" };

    [Fact]
    public async Task Case_notice_is_delivered_asynchronously_through_the_outbox()
    {
        CaseNotices.Add(_db, Request(), "A coordinator approved your assistance request.", "triage-decision:7");
        await _db.SaveChangesAsync();
        Assert.Empty(_db.CaseNotifications);

        Assert.Equal(1, await Processor().ProcessPendingAsync(CancellationToken.None));

        var notice = Assert.Single(_db.CaseNotifications.AsNoTracking());
        Assert.Equal("requester-1", notice.UserId);
        Assert.Equal(42, notice.EmergencyRequestId);
        Assert.Equal("triage-decision:7", notice.EventKey);
        Assert.NotNull(Assert.Single(_db.OutboxEvents.AsNoTracking()).ProcessedAt);
    }

    [Fact]
    public async Task Reprocessing_the_same_event_does_not_duplicate_the_notification()
    {
        CaseNotices.Add(_db, Request(), "Supplies were delivered.", "allocation-status:3:Delivered");
        await _db.SaveChangesAsync();
        await Processor().ProcessPendingAsync(CancellationToken.None);

        // Simulate a crash after the notification was stored but before the event was marked processed.
        var outboxEvent = await _db.OutboxEvents.SingleAsync();
        outboxEvent.ProcessedAt = null;
        await _db.SaveChangesAsync();
        await Processor().ProcessPendingAsync(CancellationToken.None);

        // The same event raised twice is also delivered only once.
        CaseNotices.Add(_db, Request(), "Supplies were delivered.", "allocation-status:3:Delivered");
        await _db.SaveChangesAsync();
        await Processor().ProcessPendingAsync(CancellationToken.None);

        Assert.Single(_db.CaseNotifications.AsNoTracking());
        Assert.All(_db.OutboxEvents.AsNoTracking(), row => Assert.NotNull(row.ProcessedAt));
    }

    [Fact]
    public async Task Failed_delivery_is_kept_for_retry_with_back_off()
    {
        CaseNotices.Add(_db, Request(), "Shelter placement recorded.");
        await _db.SaveChangesAsync();
        var failing = new FailingSubscriber();

        Assert.Equal(0, await Processor(failing).ProcessPendingAsync(CancellationToken.None));
        var outboxEvent = await _db.OutboxEvents.AsNoTracking().SingleAsync();
        Assert.Null(outboxEvent.ProcessedAt);
        Assert.Equal(1, outboxEvent.Attempts);
        Assert.Equal(nameof(TimeoutException), outboxEvent.LastError);
        Assert.NotNull(outboxEvent.NextAttemptAt);

        // Still inside the back-off window: no immediate retry.
        await Processor(failing).ProcessPendingAsync(CancellationToken.None);
        Assert.Equal(1, failing.Calls);
        Assert.Empty(_db.CaseNotifications);
    }

    [Fact]
    public async Task Requests_without_an_account_raise_no_event()
    {
        CaseNotices.Add(_db, new EmergencyRequest { Id = 5, RequesterUserId = null }, "Anonymous request.");
        await _db.SaveChangesAsync();
        Assert.Empty(_db.OutboxEvents);
    }

    private sealed class FailingSubscriber : IOutboxEventSubscriber
    {
        public int Calls { get; private set; }
        public bool CanHandle(string eventType) => true;

        public Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
        {
            Calls++;
            throw new TimeoutException("Simulated provider timeout.");
        }
    }
}

public sealed class TriageStrategyTests
{
    private static TriageStrategyFactory Factory(string strategy) => new(
        [new RuleBasedTriageStrategy(), new CategoryBaselineTriageStrategy()],
        Options.Create(new TriageOptions { Strategy = strategy }));

    [Fact]
    public async Task Factory_returns_the_configured_rule_based_strategy()
    {
        var strategy = Factory("RuleBased").Create();
        var result = await strategy.AssessAsync(
            new TriageInput("Rescue", "Family trapped on the roof with rising water", 4), CancellationToken.None);

        Assert.IsType<RuleBasedTriageStrategy>(strategy);
        Assert.Equal("Critical", result.Priority);
        Assert.Equal("rules-v3-i18n", result.Method);
    }

    [Fact]
    public void Factory_rejects_an_unregistered_strategy()
    {
        Assert.Throws<InvalidOperationException>(() => Factory("UnknownModel").Create());
    }

    [Theory]
    [InlineData("Rescue", "High")]
    [InlineData("Medicine", "High")]
    [InlineData("Food", "Medium")]
    public async Task Fallback_strategy_is_conservative_and_requires_verification(string category, string priority)
    {
        var result = await Factory("RuleBased").CreateFallback().AssessAsync(
            new TriageInput(category, "Details unavailable", 1), CancellationToken.None);

        Assert.Equal(priority, result.Priority);
        Assert.True(result.NeedsVerification);
        Assert.Equal("category-baseline-v1", result.Method);
    }
}
