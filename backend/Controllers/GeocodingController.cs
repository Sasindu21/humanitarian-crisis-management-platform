using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/geocoding")]
[EnableRateLimiting("geocoding")]
public sealed class GeocodingController(IGeocodingService geocoding) : ControllerBase
{
    private const string Unavailable = "The address lookup service is temporarily unavailable. Enter the location manually.";

    [HttpGet("search")]
    [EndpointSummary("Find Sri Lankan places matching an address (OpenStreetMap Nominatim)")]
    public async Task<IActionResult> Search(
        [FromQuery, Required, StringLength(200, MinimumLength = 3)] string q,
        [FromQuery, RegularExpression("^(en|si|ta)$")] string lang = "en",
        CancellationToken ct = default)
    {
        try { return Ok(await geocoding.SearchAsync(q, lang, ct)); }
        catch (GeocodingUnavailableException) { return StatusCode(503, new { message = Unavailable }); }
    }

    [HttpGet("reverse")]
    [EndpointSummary("Describe the address nearest to a coordinate in Sri Lanka")]
    public async Task<IActionResult> Reverse(
        [FromQuery, Range(-90, 90)] double lat,
        [FromQuery, Range(-180, 180)] double lon,
        [FromQuery, RegularExpression("^(en|si|ta)$")] string lang = "en",
        CancellationToken ct = default)
    {
        if (!NominatimGeocodingService.IsInSriLanka(lat, lon))
            return BadRequest(new { message = "The coordinate is outside Sri Lanka." });
        try
        {
            var result = await geocoding.ReverseAsync(lat, lon, lang, ct);
            return result is null ? NotFound(new { message = "No address was found near this point." }) : Ok(result);
        }
        catch (GeocodingUnavailableException) { return StatusCode(503, new { message = Unavailable }); }
    }
}
