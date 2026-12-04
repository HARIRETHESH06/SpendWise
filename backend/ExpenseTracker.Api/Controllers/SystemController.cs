using ExpenseTracker.Api.Services;
using ExpenseTracker.Api.Services.Ai;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SystemController(IAiService ai) : ControllerBase
{
    /// <summary>Lets the UI show whether real AI ("gemini") or the offline "demo" AI is active, and the category list.</summary>
    [HttpGet("info")]
    public IActionResult Info() => Ok(new { aiMode = ai.Mode, categories = Categories.All });
}
