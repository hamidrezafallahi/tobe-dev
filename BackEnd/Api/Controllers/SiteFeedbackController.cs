using LanguageInstitute.Application.Features.SiteContent;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

public record CreateSiteFeedbackRequest(string? Message, string? Website);

/// <summary>
/// The anonymous «پیشنهادات و انتقادات» box. Anyone can send a text; only the director reads them, because a
/// criticism may be about the staff. Create must never read <see cref="ControllerBase.User"/> or the client address.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SiteFeedbackController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = SiteSettingsRoles.Director)]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
        => (await mediator.Send(new GetSiteFeedbackQuery(page, pageSize), ct)).ToActionResult();

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    public async Task<IActionResult> Create([FromBody] CreateSiteFeedbackRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateSiteFeedbackCommand(request.Message, request.Website), ct)).ToActionResult();
}
