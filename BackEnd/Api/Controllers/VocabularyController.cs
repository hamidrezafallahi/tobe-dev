using LanguageInstitute.Application.Features.Vocabulary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Public word list (/vocabulary). Anyone can search; staff add, edit and delete words.</summary>
[ApiController]
[Route("api/[controller]")]
public class VocabularyController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(
        [FromQuery] string? q,
        [FromQuery] string? level,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct)
        => (await mediator.Send(new GetVocabularyWordsQuery(q, level, page, pageSize), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Create([FromBody] VocabularyWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateVocabularyWordCommand(
            request.Word ?? string.Empty, request.Meaning ?? string.Empty, request.Ipa, request.Example, request.Level, userId.Value), ct))
            .ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Update(int id, [FromBody] VocabularyWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateVocabularyWordCommand(
            id, request.Word ?? string.Empty, request.Meaning ?? string.Empty, request.Ipa, request.Example, request.Level, userId.Value), ct))
            .ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = SiteSettingsRoles.Content)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new DeleteVocabularyWordCommand(id, userId.Value), ct)).ToActionResult();
    }
}

public record VocabularyWordRequest(string? Word, string? Meaning, string? Ipa, string? Example, string? Level);
