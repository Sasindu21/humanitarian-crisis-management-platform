using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Analytics;

public sealed class AnalyticsCacheOptions
{
    public const string Section = "Analytics";

    /// <summary>How long an aggregate result is reused. 0 disables caching.</summary>
    public int CacheSeconds { get; set; } = 30;
}

/// <summary>
/// Decorator that reuses an analytics result for a short period per filter set. One dashboard load runs
/// about 30 aggregate queries; under sustained load SQL Server queued their memory grants
/// (RESOURCE_SEMAPHORE waits of 10–50 s) when many viewers refreshed at once. Cache misses are gated so
/// concurrent identical requests wait for the first computation instead of all hitting the database.
/// Aggregates may therefore be up to <see cref="AnalyticsCacheOptions.CacheSeconds"/> old.
/// </summary>
public sealed class CachedOperationsAnalyticsService(
    OperationsAnalyticsService inner, IMemoryCache cache, IOptions<AnalyticsCacheOptions> options) : IOperationsAnalyticsService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<OperationsAnalyticsResponse> GetAsync(OperationsAnalyticsFilter filter, CancellationToken cancellationToken)
    {
        var lifetime = TimeSpan.FromSeconds(Math.Clamp(options.Value.CacheSeconds, 0, 600));
        if (lifetime == TimeSpan.Zero) return await inner.GetAsync(filter, cancellationToken);

        var key = ("operations-analytics", filter);
        if (cache.TryGetValue(key, out OperationsAnalyticsResponse? cached) && cached is not null) return cached;

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(key, out cached) && cached is not null) return cached;
            var fresh = await inner.GetAsync(filter, cancellationToken);
            cache.Set(key, fresh, lifetime);
            return fresh;
        }
        finally
        {
            Gate.Release();
        }
    }
}
