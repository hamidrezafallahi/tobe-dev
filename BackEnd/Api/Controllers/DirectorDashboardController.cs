using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.DirectorDashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>P096 — Director educational snapshot. P097: not a Developer tool.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{RoleNames.Director},{RoleNames.Developer}")]
public class DirectorDashboardController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int termId, CancellationToken ct)
        => (await mediator.Send(new GetDirectorDashboardQuery(termId), ct)).ToActionResult();
}
