
using HumanitarianCrisis.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public HealthController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public IActionResult GetHealth()
    {
        return Ok(new
        {
            status = "Healthy",
            service = "Humanitarian Crisis Management API",
            message = "Backend API is running successfully"
        });
    }

    [HttpGet("database")]
    public async Task<IActionResult> GetDatabaseHealth()
    {
        bool connected = await _db.Database.CanConnectAsync();

        if (!connected)
        {
            return StatusCode(503, new
            {
                status = "Unhealthy",
                databaseConnected = false
            });
        }

        return Ok(new
        {
            status = "Healthy",
            databaseConnected = true
        });
    }
}
