using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Articles;
using LanguageInstitute.Application.Capabilities.StudioArticles;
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

    /// <summary>Users that can be picked as author (luca-dev: Users/selectOption).</summary>
    [HttpGet("admin/authors")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Authors(CancellationToken ct)
        => (await mediator.Send(new GetArticleAuthorsQuery(), ct)).ToActionResult();

    /// <summary>Existing tags, for suggestions in the editor.</summary>
    [HttpGet("admin/tags")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Tags(CancellationToken ct)
        => (await mediator.Send(new GetArticleTagsQuery(), ct)).ToActionResult();

    /// <summary>Uploads a thumbnail image and returns its /uploads/site/articles/… path for the thumbnailFile field.</summary>
    [HttpPost("admin/thumbnail")]
    [Authorize(Roles = Editors)]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> UploadThumbnail(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { isSuccess = false, error = "Choose an image file." });
        await using var content = file.OpenReadStream();
        return (await mediator.Send(new UploadArticleThumbnailCommand(
            new SiteImageUpload(content, file.FileName, file.ContentType, file.Length)), ct)).ToActionResult();
    }

    [HttpPost]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Create([FromBody] ArticleInput input, CancellationToken ct)
        => (await mediator.Send(new CreateArticleCommand(input, User.GetUserId()), ct)).ToActionResult();

    [HttpPut("{id:int}")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Update(int id, [FromBody] ArticleInput input, CancellationToken ct)
        => (await mediator.Send(new UpdateArticleCommand(id, input, User.GetUserId()), ct)).ToActionResult();

    // Human emergency safety action; never exposed as an MCP workload operation.
    [HttpPost("admin/{id:int}/unpublish-integration")]
    [Authorize(Roles = RoleNames.Director)]
    public async Task<IActionResult> UnpublishIntegration(int id, CancellationToken ct)
    {
        var result = await mediator.Send(new EmergencyUnpublishStudioArticle(id, User.GetUserId()), ct);
        return StatusCode(result.StatusCode, result.Payload);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Editors)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => (await mediator.Send(new DeleteArticleCommand(id, User.GetUserId()), ct)).ToActionResult();
}
