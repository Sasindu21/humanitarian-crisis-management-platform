using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Services;

public sealed class GeocodingOptions
{
    public const string Section = "Geocoding";
    public const string HttpClientName = "geocoding";

    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";
    /// <summary>Generic application identifier required by the Nominatim usage policy. No personal data.</summary>
    public string UserAgent { get; set; } = "HUMANAID-coursework-prototype/1.0";
    public int TimeoutSeconds { get; set; } = 8;
}

public sealed record GeocodeResult(string DisplayName, double Latitude, double Longitude, string? District, string? Province);

public sealed class GeocodingUnavailableException(string reason) : Exception(reason);

public interface IGeocodingService
{
    Task<IReadOnlyList<GeocodeResult>> SearchAsync(string query, string language, CancellationToken cancellationToken);
    Task<GeocodeResult?> ReverseAsync(double latitude, double longitude, string language, CancellationToken cancellationToken);
}

/// <summary>
/// OpenStreetMap Nominatim client limited to Sri Lanka. Results are cached for a day and
/// outbound calls are serialised to at most one per second, following the public usage policy.
/// </summary>
public sealed class NominatimGeocodingService(
    IHttpClientFactory httpClients,
    IMemoryCache cache,
    IOptions<GeocodingOptions> options,
    TimeProvider clock,
    ILogger<NominatimGeocodingService> logger) : IGeocodingService
{
    // Approximate Sri Lanka bounding box (including territorial waters).
    public const double MinLatitude = 5.7, MaxLatitude = 10.1, MinLongitude = 79.4, MaxLongitude = 82.1;

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastCall = DateTimeOffset.MinValue;

    public static bool IsInSriLanka(double latitude, double longitude) =>
        latitude is >= MinLatitude and <= MaxLatitude && longitude is >= MinLongitude and <= MaxLongitude;

    public async Task<IReadOnlyList<GeocodeResult>> SearchAsync(string query, string language, CancellationToken cancellationToken)
    {
        var key = $"geo:search:{language}:{query.Trim().ToLowerInvariant()}";
        if (cache.TryGetValue(key, out IReadOnlyList<GeocodeResult>? cached) && cached is not null) return cached;
        var path = $"search?format=jsonv2&addressdetails=1&limit=5&countrycodes=lk&accept-language={language}&q={Uri.EscapeDataString(query.Trim())}";
        using var document = await GetAsync(path, cancellationToken);
        var results = document.RootElement.EnumerateArray().Select(Parse).OfType<GeocodeResult>()
            .Where(row => IsInSriLanka(row.Latitude, row.Longitude)).ToArray();
        cache.Set(key, (IReadOnlyList<GeocodeResult>)results, TimeSpan.FromHours(24));
        return results;
    }

    public async Task<GeocodeResult?> ReverseAsync(double latitude, double longitude, string language, CancellationToken cancellationToken)
    {
        // Rounded to about 100 m: enough for an address hint and avoids caching exact positions.
        var lat = Math.Round(latitude, 3);
        var lon = Math.Round(longitude, 3);
        var key = $"geo:reverse:{language}:{lat}:{lon}";
        if (cache.TryGetValue(key, out GeocodeResult? cached)) return cached;
        var path = string.Create(CultureInfo.InvariantCulture,
            $"reverse?format=jsonv2&addressdetails=1&zoom=16&accept-language={language}&lat={lat}&lon={lon}");
        using var document = await GetAsync(path, cancellationToken);
        var result = document.RootElement.TryGetProperty("error", out _) ? null : Parse(document.RootElement);
        cache.Set(key, result, TimeSpan.FromHours(24));
        return result;
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled) throw new GeocodingUnavailableException("Disabled");
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastCall + TimeSpan.FromSeconds(1) - clock.GetUtcNow();
            if (wait > TimeSpan.Zero) await Task.Delay(wait, cancellationToken);
            _lastCall = clock.GetUtcNow();

            var client = httpClients.CreateClient(GeocodingOptions.HttpClientName);
            using var response = await client.GetAsync(new Uri(new Uri(settings.BaseUrl), path), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Geocoding provider returned HTTP {Status}.", (int)response.StatusCode);
                throw new GeocodingUnavailableException($"HTTP{(int)response.StatusCode}");
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException
                                          && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Geocoding provider unavailable ({ErrorType}).", exception.GetType().Name);
            throw new GeocodingUnavailableException(exception.GetType().Name);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static GeocodeResult? Parse(JsonElement element)
    {
        if (!element.TryGetProperty("lat", out var latText) || !element.TryGetProperty("lon", out var lonText)) return null;
        if (!double.TryParse(latText.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            || !double.TryParse(lonText.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) return null;
        string? district = null, province = null;
        if (element.TryGetProperty("address", out var address))
        {
            district = address.TryGetProperty("state_district", out var d) ? d.GetString()
                : address.TryGetProperty("county", out var c) ? c.GetString() : null;
            province = address.TryGetProperty("state", out var s) ? s.GetString() : null;
        }
        var name = element.TryGetProperty("display_name", out var display) ? display.GetString() ?? "" : "";
        return new GeocodeResult(name.Length > 300 ? name[..300] : name, lat, lon, district, province);
    }
}
