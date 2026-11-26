using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Automated, multilingual citizen support (rule-based; messages are not stored).</summary>
[ApiController]
[Authorize]
[Route("api/assistant")]
public sealed class SupportAssistantController : ControllerBase
{
    [HttpPost("messages")]
    [EnableRateLimiting("assistant")]
    [EndpointSummary("Get guidance in en, si or ta for a citizen's question; danger always returns emergency numbers")]
    public IActionResult Ask(AssistantInput input) => Ok(SupportAssistant.Answer(input.Message, input.Language));

    public sealed record AssistantInput(
        [Required, StringLength(500, MinimumLength = 2)] string Message,
        [Required, RegularExpression("^(en|si|ta)$")] string Language);
}
