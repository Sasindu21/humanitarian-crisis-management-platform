
using HumanitarianCrisis.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HealthController> _logger;

    public HealthController(ApplicationDbContext db, ILogger<HealthController> logger)
    {
        _db = db;
        _logger = logger;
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
    public async Task<IActionResult> GetDatabaseHealth(CancellationToken cancellationToken)
    {
        bool connected;
        try
        {
            connected = await _db.Database.CanConnectAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Database health probe failed. ExceptionType={ExceptionType}",
                exception.GetType().Name);
            connected = false;
        }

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
