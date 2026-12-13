using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.PublicSite;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PublicProgramsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] string? language, [FromQuery] string? level, CancellationToken ct)
        => (await mediator.Send(new GetPublicProgramsQuery(language, level), ct)).ToActionResult();

    [HttpGet("{programId:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(int programId, CancellationToken ct)
        => (await mediator.Send(new GetPublicProgramQuery(programId), ct)).ToActionResult();

    [HttpGet("classes/{classId:int}/placement")]
    [AllowAnonymous]
    public async Task<IActionResult> PlacementClass(int classId, CancellationToken ct)
        => (await mediator.Send(new GetPublicPlacementClassQuery(classId), ct)).ToActionResult();

    [HttpGet("admin")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Admin(CancellationToken ct)
        => (await mediator.Send(new GetProgramPublicProfilesAdminQuery(), ct)).ToActionResult();

    [HttpPut("{programId:int}/profile")]
    [Authorize(Roles = PublicSiteRoles.Staff)]
    public async Task<IActionResult> Upsert(int programId, [FromBody] UpsertProgramPublicProfileRequest request, CancellationToken ct)
    {
        var actor = User.GetUserId();
        if (actor is null) return Unauthorized();
        return (await mediator.Send(new UpsertProgramPublicProfileCommand(programId, request.Language,
            request.ShortDescription, request.Description, request.Highlights, request.Audience,
            request.ImageUrl, request.IsPublished, request.SortOrder, actor.Value), ct)).ToActionResult();
    }
}

public record UpsertProgramPublicProfileRequest(string? Language, string? ShortDescription, string? Description,
    string? Highlights, string? Audience, string? ImageUrl, bool IsPublished, int SortOrder = 0);
