using HumanitarianCrisis.Api.Services;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class PasswordResetSafeguardsTests
{
    [Fact]
    public void Address_budget_enforces_cooldown_three_per_hour_and_window_expiry()
    {
        var clock = new ManualTimeProvider();
        var queue = new PasswordResetQueue(clock);
        Assert.True(queue.TryEnqueue("person@example.invalid"));
        Assert.False(queue.TryEnqueue("person@example.invalid"));
        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.False(queue.TryEnqueue("person@example.invalid"));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(queue.TryEnqueue("person@example.invalid"));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(queue.TryEnqueue("person@example.invalid"));
        clock.Advance(TimeSpan.FromMinutes(57));
        Assert.False(queue.TryEnqueue("person@example.invalid"));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(queue.TryEnqueue("person@example.invalid"));
    }

    [Fact]
    public void Address_budget_matches_identity_case_whitespace_and_unicode_normalization()
    {
        var queue = new PasswordResetQueue(new ManualTimeProvider());
        Assert.True(queue.TryEnqueue(" josé@example.invalid "));
        Assert.False(queue.TryEnqueue("JOSÉ@EXAMPLE.INVALID"));
        Assert.False(queue.TryEnqueue("jose\u0301@example.invalid"));
    }

    [Fact]
    public async Task Queue_capacity_is_bounded_and_a_full_queue_does_not_consume_the_address_budget()
    {
        var queue = new PasswordResetQueue(new ManualTimeProvider());
        for (var index = 0; index < 100; index++)
            Assert.True(queue.TryEnqueue($"person{index}@example.invalid"));
        Assert.False(queue.TryEnqueue("overflow@example.invalid"));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await using var reader = queue.ReadAllAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        Assert.Equal("person0@example.invalid", reader.Current);
        Assert.True(queue.TryEnqueue("overflow@example.invalid"));
        Assert.False(queue.TryEnqueue("overflow@example.invalid"));
    }

    [Theory]
    [InlineData("", false, true)]
    [InlineData("   ", false, true)]
    [InlineData("https://humanaid.example", false, true)]
    [InlineData("https://humanaid.example:8443/", false, true)]
    [InlineData("http://humanaid.example", false, false)]
    [InlineData("http://localhost:5110", false, false)]
    [InlineData("http://localhost:5110", true, true)]
    [InlineData("http://127.0.0.1:5110", true, true)]
    [InlineData("http://[::1]:5110", true, true)]
    [InlineData("http://humanaid.example", true, false)]
    [InlineData("https://humanaid.example/path", false, false)]
    [InlineData("https://humanaid.example?return=attacker", false, false)]
    [InlineData("https://humanaid.example#fragment", false, false)]
    [InlineData("https://user:password@humanaid.example", false, false)]
    [InlineData("//humanaid.example", false, false)]
    [InlineData("not a URL", false, false)]
    [InlineData("file:///example", false, false)]
    public void Reset_origin_accepts_only_a_configured_safe_origin(string origin, bool development, bool expected)
        => Assert.Equal(expected, PasswordResetOptions.IsValidOrigin(origin, development));

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        internal void Advance(TimeSpan interval) => _now += interval;
    }
}
