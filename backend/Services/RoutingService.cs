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

    /// <summary>After a failure, skip the external service for this long and use labelled estimates (circuit breaker).</summary>
    public int FailureCooldownSeconds { get; set; } = 60;

    /// <summary>Most destinations sent in one table request.</summary>
    public int MaxTableDestinations { get; set; } = 25;
    public string UserAgent { get; set; } = "HUMANAID-coursework-prototype/1.0";
}

public sealed record RouteEstimate(double DistanceKm, double? DurationMinutes, string Source, string Method);

public sealed record GeoPoint(double Latitude, double Longitude);

public interface IRoutingService
{
    Task<RouteEstimate> RouteAsync(double fromLat, double fromLon, double toLat, double toLon, CancellationToken cancellationToken);

    /// <summary>
    /// Road distance and driving time from one origin to many destinations in a single request, in
    /// destination order. Any pair the service cannot answer gets a labelled straight-line estimate.
    /// </summary>
    Task<IReadOnlyList<RouteEstimate>> RoutesFromAsync(GeoPoint origin, IReadOnlyList<GeoPoint> destinations, CancellationToken cancellationToken);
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
    private DateTimeOffset _unavailableUntil = DateTimeOffset.MinValue;

    private bool CoolingDown => DateTimeOffset.UtcNow < _unavailableUntil;

    private void MarkUnavailable(Exception exception)
    {
        _unavailableUntil = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, options.Value.FailureCooldownSeconds));
        logger.LogWarning("Routing service unavailable ({ErrorType}); using straight-line estimates for {Seconds} s.",
            exception.GetType().Name, options.Value.FailureCooldownSeconds);
    }

    private static string PairKey(double fromLat, double fromLon, double toLat, double toLon) =>
        string.Create(CultureInfo.InvariantCulture, $"route:{fromLat:F4},{fromLon:F4}:{toLat:F4},{toLon:F4}");

    /// <summary>
    /// Origins are coarsened to about 110 m before leaving the platform, so an external service never
    /// receives a household's exact position. Depots and shelters are operational sites and are sent as stored.
    /// </summary>
    internal static GeoPoint Coarsen(GeoPoint point) => new(Math.Round(point.Latitude, 3), Math.Round(point.Longitude, 3));

    public async Task<IReadOnlyList<RouteEstimate>> RoutesFromAsync(GeoPoint origin, IReadOnlyList<GeoPoint> destinations, CancellationToken cancellationToken)
    {
        var from = Coarsen(origin);
        var results = new RouteEstimate?[destinations.Count];
        var missing = new List<int>();
        for (var index = 0; index < destinations.Count; index++)
        {
            var to = destinations[index];
            if (cache.TryGetValue(PairKey(from.Latitude, from.Longitude, to.Latitude, to.Longitude), out RouteEstimate? cached) && cached is not null)
                results[index] = cached;
            else missing.Add(index);
        }

        foreach (var chunk in missing.Chunk(Math.Max(1, options.Value.MaxTableDestinations)))
        {
            if (CoolingDown) break;
            await Gate.WaitAsync(cancellationToken);
            try
            {
                var wait = _lastCall.AddSeconds(1) - DateTimeOffset.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, cancellationToken);
                _lastCall = DateTimeOffset.UtcNow;
                var points = string.Join(';', new[] { from }.Concat(chunk.Select(index => destinations[index]))
                    .Select(point => string.Create(CultureInfo.InvariantCulture, $"{point.Longitude:F6},{point.Latitude:F6}")));
                var targets = string.Join(';', Enumerable.Range(1, chunk.Length));
                var url = $"{options.Value.BaseUrl.TrimEnd('/')}/table/v1/driving/{points}?sources=0&destinations={targets}&annotations=distance,duration";
                using var response = await httpClients.CreateClient(RoutingOptions.HttpClientName).GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                var root = json.RootElement;
                if (root.GetProperty("code").GetString() != "Ok") throw new InvalidOperationException("The routing table request failed.");
                var distances = root.GetProperty("distances")[0];
                var durations = root.GetProperty("durations")[0];
                for (var position = 0; position < chunk.Length; position++)
                {
                    var index = chunk[position];
                    var to = destinations[index];
                    if (distances[position].ValueKind != JsonValueKind.Number || durations[position].ValueKind != JsonValueKind.Number)
                    {
                        // No road route (for example an island or a closed road): keep a labelled estimate.
                        var straight = StraightLine(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
                        results[index] = straight with { Source = "NoRoadRoute", Method = "No road route was found; straight-line distance only." };
                        continue;
                    }
                    var estimate = new RouteEstimate(Math.Round(distances[position].GetDouble() / 1000, 1),
                        Math.Round(durations[position].GetDouble() / 60, 0), "OSRM", "Road route (driving) from OpenStreetMap data.");
                    cache.Set(PairKey(from.Latitude, from.Longitude, to.Latitude, to.Longitude), estimate, TimeSpan.FromHours(1));
                    results[index] = estimate;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                MarkUnavailable(exception);
                break;
            }
            finally
            {
                Gate.Release();
            }
        }

        return results.Select((estimate, index) => estimate
            ?? StraightLine(from.Latitude, from.Longitude, destinations[index].Latitude, destinations[index].Longitude)).ToArray();
    }

    public async Task<RouteEstimate> RouteAsync(double fromLat, double fromLon, double toLat, double toLon, CancellationToken cancellationToken)
    {
        var key = PairKey(fromLat, fromLon, toLat, toLon);
        if (cache.TryGetValue(key, out RouteEstimate? cached) && cached is not null) return cached;
        if (CoolingDown) return StraightLine(fromLat, fromLon, toLat, toLon);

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
            MarkUnavailable(exception);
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
