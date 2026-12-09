using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.ContentLanguages;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ContentLanguagesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct)
        => (await mediator.Send(new GetContentLanguagesQuery(), ct)).ToActionResult();

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
        => (await mediator.Send(new GetContentLanguageQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = $"{SiteSettingsRoles.Content},{RoleNames.Teacher}")]
    public async Task<IActionResult> Add(AddContentLanguageRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new AddContentLanguageCommand(request.Name), ct);
        if (result.StatusCode == StatusCodes.Status201Created && result.Data is { } language)
            return CreatedAtAction(nameof(GetById), new { id = language.Id }, result);
        return result.ToActionResult();
    }
}

/// <summary>The name to add to the vocabulary and grammar language catalog.</summary>
public sealed record AddContentLanguageRequest(string? Name);
