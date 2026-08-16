using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.InstitutePolicies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>P095/P097 — read-only institute policy flags from config. Developer tools only.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.Developer)]
public class FeaturesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
        => (await mediator.Send(new GetInstituteFeaturesQuery(), ct)).ToActionResult();
}
