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
    public async Task<IActionResult> ListPublished(CancellationToken ct)
        => (await mediator.Send(new GetPublishedGrammarLessonsQuery(), ct)).ToActionResult();

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
        => (await mediator.Send(new GetGrammarLessonBySlugQuery(slug), ct)).ToActionResult();

    [HttpGet("admin/all")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> ListAll(CancellationToken ct)
        => (await mediator.Send(new GetAllGrammarLessonsQuery(), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Create([FromBody] CreateGrammarRequest request, CancellationToken ct)
        => (await mediator.Send(new CreateGrammarLessonCommand(
            request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, request.IsPublished, User.GetUserId()), ct))
            .ToActionResult();

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateGrammarRequest request, CancellationToken ct)
        => (await mediator.Send(new UpdateGrammarLessonCommand(
            id, request.Title, request.Slug, request.Summary, request.Level,
            request.ContentHtml, request.ContentMd, request.PdfPath, request.IsPublished, User.GetUserId()), ct))
            .ToActionResult();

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
    bool IsPublished);

public record UpdateGrammarRequest(
    string Title,
    string Slug,
    string Summary,
    string Level,
    string? ContentHtml,
    string? ContentMd,
    string? PdfPath,
    bool IsPublished);
