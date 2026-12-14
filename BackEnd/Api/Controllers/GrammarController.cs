using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Grammar;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GrammarController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ListPublished([FromQuery] int? languageId, CancellationToken ct)
        => (await mediator.Send(new GetPublishedGrammarLessonsQuery(languageId), ct)).ToActionResult();

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
        => (await mediator.Send(new GetGrammarLessonBySlugQuery(slug), ct)).ToActionResult();

    [HttpGet("admin/all")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> ListAll([FromQuery] int? languageId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetAllGrammarLessonsQuery(userId.Value, languageId), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Create([FromBody] CreateGrammarRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateGrammarLessonCommand(
            request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, request.IsPublished, User.GetUserId(),
            request.RelatedCourseId, request.Practice, request.LanguageId, request.RelatedProgramId), ct))
            .ToActionResult();

    [HttpGet("admin/{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> GetForEdit(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new GetGrammarLessonForEditQuery(id, userId.Value), ct)).ToActionResult();
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer},{RoleNames.Teacher}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateGrammarRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateGrammarLessonCommand(
            id, request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, request.IsPublished, User.GetUserId(),
            request.RelatedCourseId, request.Practice, request.LanguageId, request.RelatedProgramId), ct))
            .ToActionResult();

    [HttpPost("{id:int}/publish")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Publish(int id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (userId is null) return Unauthorized();
        return (await mediator.Send(new PublishGrammarLessonCommand(id, userId.Value), ct)).ToActionResult();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteGrammarLessonCommand(id, User.GetUserId()), ct)).ToActionResult();
}

public record CreateGrammarRequest(
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? RelatedCourseId = null,
    List<GrammarPracticeInput>? Practice = null,
    int? LanguageId = null,
    int? RelatedProgramId = null);

public record UpdateGrammarRequest(
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished,
    int? RelatedCourseId = null,
    List<GrammarPracticeInput>? Practice = null,
    int? LanguageId = null,
    int? RelatedProgramId = null);
