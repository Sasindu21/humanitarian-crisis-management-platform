using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Services;

public sealed class RoutingOptions
{
    public const string Section = "Routing";
    public const string HttpClientName = "routing";

    /// <summary>OSRM-compatible routing server. The public demo allows light use only; self-host for production.</summary>
    public string BaseUrl { get; set; } = "https://router.project-osrm.org";
    public int TimeoutSeconds { get; set; } = 8;
    public string UserAgent { get; set; } = "HUMANAID-coursework-prototype/1.0";
}

public sealed record RouteEstimate(double DistanceKm, double? DurationMinutes, string Source, string Method);

public interface IRoutingService
{
    Task<RouteEstimate> RouteAsync(double fromLat, double fromLon, double toLat, double toLon, CancellationToken cancellationToken);
}

/// <summary>
/// Road distance and driving time from an external OSRM routing service, cached for an hour and
/// limited to one outbound request per second. When the service is unavailable the result falls back
/// to a clearly labelled straight-line estimate so the workflow continues (graceful degradation).
/// </summary>
public sealed class OsrmRoutingService(IHttpClientFactory httpClients, IMemoryCache cache, IOptions<RoutingOptions> options,
    ILogger<OsrmRoutingService> logger) : IRoutingService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastCall = DateTimeOffset.MinValue;

    public async Task<RouteEstimate> RouteAsync(double fromLat, double fromLon, double toLat, double toLon, CancellationToken cancellationToken)
    {
        var key = string.Create(CultureInfo.InvariantCulture, $"route:{fromLat:F4},{fromLon:F4}:{toLat:F4},{toLon:F4}");
        if (cache.TryGetValue(key, out RouteEstimate? cached) && cached is not null) return cached;

        await Gate.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastCall.AddSeconds(1) - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, cancellationToken);
            _lastCall = DateTimeOffset.UtcNow;
            var url = string.Create(CultureInfo.InvariantCulture,
                $"{options.Value.BaseUrl.TrimEnd('/')}/route/v1/driving/{fromLon:F6},{fromLat:F6};{toLon:F6},{toLat:F6}?overview=false&alternatives=false&steps=false");
            using var response = await httpClients.CreateClient(RoutingOptions.HttpClientName).GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = json.RootElement;
            if (root.GetProperty("code").GetString() != "Ok" || root.GetProperty("routes").GetArrayLength() == 0)
                throw new InvalidOperationException("No route was found.");
            var route = root.GetProperty("routes")[0];
            var estimate = new RouteEstimate(Math.Round(route.GetProperty("distance").GetDouble() / 1000, 1),
                Math.Round(route.GetProperty("duration").GetDouble() / 60, 0), "OSRM", "Road route (driving) from OpenStreetMap data.");
            cache.Set(key, estimate, TimeSpan.FromHours(1));
            return estimate;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Routing service unavailable ({ErrorType}); returning a straight-line estimate.", exception.GetType().Name);
            return StraightLine(fromLat, fromLon, toLat, toLon);
        }
        finally
        {
            Gate.Release();
        }
    }

    public static RouteEstimate StraightLine(double fromLat, double fromLon, double toLat, double toLon)
    {
        const double earthRadiusKm = 6371;
        double Radians(double degrees) => degrees * Math.PI / 180;
        var dLat = Radians(toLat - fromLat);
        var dLon = Radians(toLon - fromLon);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(Radians(fromLat)) * Math.Cos(Radians(toLat)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var km = earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return new RouteEstimate(Math.Round(km, 1), null, "StraightLine",
            "Routing service unavailable: straight-line distance only; road distance and travel time will be longer.");
    }
}
