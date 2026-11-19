using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Route("api/weather-advisories")]
public sealed class WeatherAdvisoriesController(IHttpClientFactory clients, IMemoryCache cache) : ControllerBase
{
    [HttpGet("{language}")]
    public async Task<IActionResult> Feed(string language, CancellationToken ct)
    {
        if (language is not ("en" or "si" or "ta")) return NotFound();
        var key = $"weather-advisories:{language}";
        if (cache.TryGetValue<string>(key, out var cached) && cached is not null)
            return Content(cached, "application/rss+xml; charset=utf-8");
        try
        {
            using var client = clients.CreateClient("official-weather");
            using var response = await client.GetAsync($"/cap/{language}/rss.xml", ct);
            if (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/rss+xml")
            {
                var xml = await response.Content.ReadAsStringAsync(ct);
                cache.Set(key, xml, TimeSpan.FromMinutes(2));
                return Content(xml, "application/rss+xml; charset=utf-8");
            }
        }
        catch (HttpRequestException)
        {
            // The browser presents the publisher links if its feed is unavailable.
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // The upstream publisher timed out.
        }
        return StatusCode(StatusCodes.Status502BadGateway, new { message = "The official weather feed is unavailable." });
    }
}
