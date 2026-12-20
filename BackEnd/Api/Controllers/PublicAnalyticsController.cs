using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("api/PublicAnalytics")]
public sealed class PublicAnalyticsController(IPublicAnalyticsService analytics, IConfiguration config) : ControllerBase
{
    public sealed record Input(string PageKind, string Event);
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("public-analytics")]
    [RequestSizeLimit(1024)]
    public async Task<IActionResult> Record(Input input, CancellationToken ct)
    {
        if (!config.GetValue<bool>("PublicAnalytics:Enabled")) return NoContent();
        try { await analytics.RecordAsync(input.PageKind, input.Event, ct); return NoContent(); }
        catch (ArgumentException) { return BadRequest(); }
    }

    [HttpGet]
    [Authorize(Roles = "Director,Developer")]
    public async Task<IActionResult> Summary(CancellationToken ct, int days = 30)
    {
        try { return Ok(new { isSuccess = true, data = await analytics.SummaryAsync(days, ct) }); }
        catch (ArgumentException) { return BadRequest(); }
    }
}
