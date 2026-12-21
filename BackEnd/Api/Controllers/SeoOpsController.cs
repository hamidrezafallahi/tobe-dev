using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/SeoOps")]
[Authorize(Roles = "Director,Developer")]
public sealed class SeoOpsController(ISeoOpsService seo) : ControllerBase
{
    [HttpGet("indexnow-history")]
    public async Task<IActionResult> IndexNowHistory(CancellationToken ct, int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest();
        return Ok(new { isSuccess = true, data = await seo.IndexNowHistoryAsync(page, pageSize, ct) });
    }

    [HttpGet("{kind:regex(^(inventory|metadata|education-metadata|refresh|links|settings|health)$)}")]
    public async Task<IActionResult> Report(string kind, CancellationToken ct, int take = 20, int staleDays = 90, int articleId = 0)
    {
        try
        {
            var data = await seo.ReportAsync(kind, take, staleDays, articleId, ct);
            return data is null ? NotFound() : Ok(new { isSuccess = true, data });
        }
        catch (ArgumentException) { return BadRequest(); }
    }
}
