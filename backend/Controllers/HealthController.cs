
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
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
}
