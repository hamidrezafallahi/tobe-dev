using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Articles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Blog articles: public list and page by slug; staff write and publish them in the panel.</summary>
[ApiController]
[Route("api/[controller]")]
public class ArticlesController(IMediator mediator) : ControllerBase
{
    private const string Editors = $"{RoleNames.Director},{RoleNames.Staff},{RoleNames.Developer}";

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ListPublished(CancellationToken ct)
        => (await mediator.Send(new GetPublishedArticlesQuery(), ct)).ToActionResult();

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
        => (await mediator.Send(new GetArticleBySlugQuery(slug), ct)).ToActionResult();

    [HttpGet("admin/all")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> ListAll(CancellationToken ct)
        => (await mediator.Send(new GetAllArticlesQuery(), ct)).ToActionResult();

    [HttpGet("admin/{id:int}")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> GetForEdit(int id, CancellationToken ct)
        => (await mediator.Send(new GetArticleForEditQuery(id), ct)).ToActionResult();

    [HttpPost]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Create([FromBody] ArticleInput input, CancellationToken ct)
        => (await mediator.Send(new CreateArticleCommand(input, User.GetUserId()), ct)).ToActionResult();

    [HttpPut("{id:int}")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Update(int id, [FromBody] ArticleInput input, CancellationToken ct)
        => (await mediator.Send(new UpdateArticleCommand(id, input, User.GetUserId()), ct)).ToActionResult();

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteArticleCommand(id, User.GetUserId()), ct)).ToActionResult();
}
