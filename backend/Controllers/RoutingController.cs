using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Distance and travel-time estimates between two points in Sri Lanka.</summary>
[ApiController]
[Authorize]
[Route("api/routing")]
public sealed class RoutingController(IRoutingService routing) : ControllerBase
{
    [HttpGet("route")]
    [EnableRateLimiting("geocoding")]
    [EndpointSummary("Road distance and driving time via OSRM, with a straight-line fallback")]
    public async Task<IActionResult> Route(
        [FromQuery, Range(5.7, 10.1)] double fromLat, [FromQuery, Range(79.4, 82.1)] double fromLon,
        [FromQuery, Range(5.7, 10.1)] double toLat, [FromQuery, Range(79.4, 82.1)] double toLon,
        CancellationToken ct) =>
        Ok(await routing.RouteAsync(fromLat, fromLon, toLat, toLon, ct));
}
