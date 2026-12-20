using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/SeoSettings")]
[Authorize(Roles = "Director,Developer")]
public sealed class SeoSettingsController(ISeoOpsService seo) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(new { isSuccess = true, data = await seo.SettingsAsync(ct) });

    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<IActionResult> Resolve([FromQuery] string path, CancellationToken ct) =>
        !SeoPublicRoutes.IsPublicPath(path) ? BadRequest() : Ok(new { isSuccess = true, data = await seo.ResolveAsync(path, ct) });

    [HttpGet("sitemap")]
    [AllowAnonymous]
    public async Task<IActionResult> Sitemap(CancellationToken ct) => Ok(new { isSuccess = true,
        data = (await seo.SettingsAsync(ct)).Where(x => x.IsActive).Select(x => new {
            x.Id, x.RoutePath, x.MatchPrefix, x.CanonicalPath, x.RobotsIndex, x.Priority, x.IsActive, x.UpdatedAtUtc }) });

    [HttpPut]
    public async Task<IActionResult> Save(SeoSetting input, CancellationToken ct)
    {
        try { return Ok(new { isSuccess = true, data = await seo.SaveAsync(input, ct) }); }
        catch (ArgumentException ex) { return BadRequest(new { isSuccess = false, error = ex.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) => await seo.DeleteAsync(id, ct)
        ? Ok(new { isSuccess = true }) : NotFound();
}
