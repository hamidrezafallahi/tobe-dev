using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Vocabulary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Word list. Anyone searches the published words (/vocabulary); teachers and staff search every word, including drafts
/// (panel, classroom pin search). Teachers add drafts and edit their own; staff edit, publish and delete any word.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class VocabularyController(IMediator mediator) : ControllerBase
{
    private const string Authors = $"{SiteSettingsRoles.Content},{RoleNames.Teacher}";

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(
        [FromQuery] string? q,
        [FromQuery] string? level,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] int? languageId,
        CancellationToken ct)
        => (await mediator.Send(new GetVocabularyWordsQuery(q, level, page, pageSize, LanguageId: languageId), ct)).ToActionResult();

    [HttpGet("admin")]
    [Authorize(Roles = Authors)]
    public async Task<IActionResult> ListAll(
        [FromQuery] string? q,
        [FromQuery] string? level,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] int? languageId,
        [FromQuery] bool drafts,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetVocabularyWordsQuery(q, level, page, pageSize, userId.Value, drafts, languageId), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = Authors)]
    public async Task<IActionResult> Create([FromBody] VocabularyWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new CreateVocabularyWordCommand(
            request.Word ?? string.Empty, request.Meaning ?? string.Empty, request.Ipa, request.Example, request.Level, userId.Value,
            request.PartOfSpeech, request.IsPublished, request.LanguageId), ct))
            .ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Authors)]
    public async Task<IActionResult> Update(int id, [FromBody] VocabularyWordRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new UpdateVocabularyWordCommand(
            id, request.Word ?? string.Empty, request.Meaning ?? string.Empty, request.Ipa, request.Example, request.Level, userId.Value,
            request.PartOfSpeech, request.IsPublished, request.LanguageId), ct))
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

public record VocabularyWordRequest(
    string? Word,
    string? Meaning,
    string? Ipa,
    string? Example,
    string? Level,
    string? PartOfSpeech = null,
    bool? IsPublished = null,
    int? LanguageId = null);
