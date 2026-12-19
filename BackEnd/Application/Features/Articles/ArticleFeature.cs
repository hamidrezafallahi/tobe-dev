using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.SiteContent;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Articles;

// ----- DTOs (field names match luca-dev's BlogDto) -----

/// <summary>A tag on an article.</summary>
public record TagDto(int Id, string Name, string Slug);

/// <summary>A user that can be picked as an article author.</summary>
public record ArticleAuthorOptionDto(int Id, string FullName, string Role);

/// <summary>An article on the public list (no bodies).</summary>
public record ArticleSummaryDto(
    int Id,
    string TitleFa,
    string TitleEn,
    string Slug,
    string ExcerptFa,
    string ExcerptEn,
    string? ThumbnailFile,
    int? AuthorId,
    string? AuthorName,
    IReadOnlyList<TagDto> BlogTags,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int ReadMinutes);

/// <summary>A whole article (public page and panel editor).</summary>
public record ArticleDto(
    int Id,
    string TitleFa,
    string IntroFa,
    string ContentFa,
    string ConclusionFa,
    string? ExcerptFa,
    string? MetaDescriptionFa,
    string? MetaKeywordsFa,
    string TitleEn,
    string IntroEn,
    string ContentEn,
    string ConclusionEn,
    string? ExcerptEn,
    string? MetaDescriptionEn,
    string? MetaKeywordsEn,
    string Slug,
    string? ThumbnailFile,
    int? AuthorId,
    string? AuthorName,
    IReadOnlyList<TagDto> BlogTags,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int ReadMinutes);

/// <summary>Body of create/update requests. Tags are names; unknown names become new tags.</summary>
public record ArticleInput(
    string? TitleFa,
    string? IntroFa,
    string? ContentFa,
    string? ConclusionFa,
    string? ExcerptFa,
    string? MetaDescriptionFa,
    string? MetaKeywordsFa,
    string? TitleEn,
    string? IntroEn,
    string? ContentEn,
    string? ConclusionEn,
    string? ExcerptEn,
    string? MetaDescriptionEn,
    string? MetaKeywordsEn,
    string? Slug,
    string? ThumbnailFile,
    int? AuthorId,
    IReadOnlyList<string>? Tags,
    bool IsPublished)
{
    public ArticleContent ToContent() => new(
        TitleFa, IntroFa, ContentFa, ConclusionFa, ExcerptFa, MetaDescriptionFa, MetaKeywordsFa,
        TitleEn, IntroEn, ContentEn, ConclusionEn, ExcerptEn, MetaDescriptionEn, MetaKeywordsEn,
        Slug, ThumbnailFile, AuthorId, IsPublished);
}

internal static class ArticleMap
{
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static DateTime? Utc(DateTime? value) => value is null ? null : Utc(value.Value);

    private static IReadOnlyList<TagDto> Tags(Article a) => a.ArticleTags
        .Where(l => l.Tag is not null && !l.Tag.IsDeleted)
        .OrderBy(l => l.Id)
        .Select(l => new TagDto(l.Tag.Id, l.Tag.Name, l.Tag.Slug))
        .ToList();

    public static ArticleSummaryDto Summary(Article a) => new(
        a.Id, a.TitleFa, a.TitleEn, a.Slug, a.GetExcerptFa(), a.GetExcerptEn(), a.ThumbnailFile,
        a.AuthorId, a.Author?.FullName, Tags(a), a.IsPublished,
        Utc(a.PublishedAt), Utc(a.CreatedAt), Utc(a.UpdatedAt), a.ReadMinutes());

    public static ArticleDto Full(Article a) => new(
        a.Id, a.TitleFa, a.IntroFa, a.ContentFa, a.ConclusionFa, a.ExcerptFa, a.MetaDescriptionFa, a.MetaKeywordsFa,
        a.TitleEn, a.IntroEn, a.ContentEn, a.ConclusionEn, a.ExcerptEn, a.MetaDescriptionEn, a.MetaKeywordsEn,
        a.Slug, a.ThumbnailFile, a.AuthorId, a.Author?.FullName, Tags(a), a.IsPublished,
        Utc(a.PublishedAt), Utc(a.CreatedAt), Utc(a.UpdatedAt), a.ReadMinutes());

    public static IQueryable<Article> WithRelations(this IQueryable<Article> q) =>
        q.Include(a => a.Author).Include(a => a.ArticleTags).ThenInclude(l => l.Tag);
}

internal static class ArticleRules
{
    /// <summary>Roles whose users can be picked as article authors.</summary>
    public static readonly string[] AuthorRoles = [RoleNames.Director, RoleNames.Staff, RoleNames.Teacher, RoleNames.Developer];

    public static async Task<string?> CheckAuthorAsync(IUnitOfWork db, int? authorId, CancellationToken ct)
    {
        if (authorId is null or <= 0) return "Author is required.";
        var ok = await db.Users.AnyAsync(u => u.Id == authorId && AuthorRoles.Contains(u.Role.Name), ct);
        return ok ? null : "The selected author was not found.";
    }

    /// <summary>Finds the tags by slug and creates the missing ones (not saved yet).</summary>
    public static async Task<List<Tag>> ResolveTagsAsync(IUnitOfWork db, IReadOnlyList<string>? names, int? userId, CancellationToken ct)
    {
        var wanted = (names ?? [])
            .SelectMany(n => (n ?? string.Empty).Split([',', '،'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(n => n.Length > 0)
            .Select(n => Tag.Create(n, userId))
            .DistinctBy(t => t.Slug)
            .ToList();
        if (wanted.Count == 0) return [];
        if (wanted.Count > Article.MaxTags)
            throw new DomainException($"An article can have at most {Article.MaxTags} tags.");

        var slugs = wanted.Select(t => t.Slug).ToList();
        var existing = await db.Tags.IgnoreQueryFilters().Where(t => slugs.Contains(t.Slug)).ToListAsync(ct);
        var result = new List<Tag>();
        foreach (var tag in wanted)
        {
            var found = existing.FirstOrDefault(t => t.Slug == tag.Slug);
            if (found is null) db.Tags.Add(tag);
            result.Add(found ?? tag);
        }
        return result;
    }
}

// ----- queries -----

public record GetPublishedArticlesQuery : IRequest<ServiceResult<List<ArticleSummaryDto>>>;

public record GetArticleBySlugQuery(string Slug) : IRequest<ServiceResult<ArticleDto>>;

public record GetAllArticlesQuery : IRequest<ServiceResult<List<ArticleSummaryDto>>>;

public record GetArticleForEditQuery(int Id) : IRequest<ServiceResult<ArticleDto>>;

public record GetArticleAuthorsQuery : IRequest<ServiceResult<List<ArticleAuthorOptionDto>>>;

public record GetArticleTagsQuery : IRequest<ServiceResult<List<TagDto>>>;

public class GetPublishedArticlesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublishedArticlesQuery, ServiceResult<List<ArticleSummaryDto>>>
{
    public async Task<ServiceResult<List<ArticleSummaryDto>>> Handle(GetPublishedArticlesQuery request, CancellationToken ct)
    {
        var rows = await db.Articles.WithRelations().Where(a => a.IsPublished)
            .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .ToListAsync(ct);
        return ServiceResult<List<ArticleSummaryDto>>.Ok(rows.Select(ArticleMap.Summary).ToList());
    }
}

public class GetArticleBySlugQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetArticleBySlugQuery, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(GetArticleBySlugQuery request, CancellationToken ct)
    {
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        var article = await db.Articles.WithRelations()
            .FirstOrDefaultAsync(a => a.Slug == slug && a.IsPublished, ct);
        return article is null
            ? ServiceResult<ArticleDto>.NotFound("Article not found.")
            : ServiceResult<ArticleDto>.Ok(ArticleMap.Full(article));
    }
}

public class GetAllArticlesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAllArticlesQuery, ServiceResult<List<ArticleSummaryDto>>>
{
    public async Task<ServiceResult<List<ArticleSummaryDto>>> Handle(GetAllArticlesQuery request, CancellationToken ct)
    {
        var rows = await db.Articles.WithRelations()
            .OrderByDescending(a => a.UpdatedAt ?? a.CreatedAt)
            .ToListAsync(ct);
        return ServiceResult<List<ArticleSummaryDto>>.Ok(rows.Select(ArticleMap.Summary).ToList());
    }
}

public class GetArticleForEditQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetArticleForEditQuery, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(GetArticleForEditQuery request, CancellationToken ct)
    {
        var article = await db.Articles.WithRelations().FirstOrDefaultAsync(a => a.Id == request.Id, ct);
        return article is null
            ? ServiceResult<ArticleDto>.NotFound("Article not found.")
            : ServiceResult<ArticleDto>.Ok(ArticleMap.Full(article));
    }
}

public class GetArticleAuthorsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetArticleAuthorsQuery, ServiceResult<List<ArticleAuthorOptionDto>>>
{
    public async Task<ServiceResult<List<ArticleAuthorOptionDto>>> Handle(GetArticleAuthorsQuery request, CancellationToken ct)
    {
        var rows = await db.Users
            .Where(u => u.IsActive && ArticleRules.AuthorRoles.Contains(u.Role.Name))
            .OrderBy(u => (u.FirstName + " " + u.LastName))
            .Select(u => new ArticleAuthorOptionDto(u.Id, (u.FirstName + " " + u.LastName), u.Role.Name))
            .ToListAsync(ct);
        return ServiceResult<List<ArticleAuthorOptionDto>>.Ok(rows);
    }
}

public class GetArticleTagsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetArticleTagsQuery, ServiceResult<List<TagDto>>>
{
    public async Task<ServiceResult<List<TagDto>>> Handle(GetArticleTagsQuery request, CancellationToken ct)
    {
        var rows = await db.Tags.OrderBy(t => t.Name).Select(t => new TagDto(t.Id, t.Name, t.Slug)).ToListAsync(ct);
        return ServiceResult<List<TagDto>>.Ok(rows);
    }
}

// ----- commands -----

public record CreateArticleCommand(ArticleInput Input, int? CurrentUserId) : IRequest<ServiceResult<ArticleDto>>;

public record UpdateArticleCommand(int Id, ArticleInput Input, int? CurrentUserId) : IRequest<ServiceResult<ArticleDto>>;

public record DeleteArticleCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

/// <summary>Saves an article thumbnail under /uploads/site/articles and returns its public path.</summary>
public record UploadArticleThumbnailCommand(SiteImageUpload Image) : IRequest<ServiceResult<ArticleThumbnailDto>>;

public record ArticleThumbnailDto(string ThumbnailFile);

public class CreateArticleCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateArticleCommand, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(CreateArticleCommand request, CancellationToken ct)
    {
        var i = request.Input;
        if (await ArticleRules.CheckAuthorAsync(db, i.AuthorId, ct) is { } authorError)
            return ServiceResult<ArticleDto>.Failed(authorError);

        var article = Article.Create(i.ToContent(), request.CurrentUserId);
        if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == article.Slug, ct))
            return ServiceResult<ArticleDto>.Failed("Slug already exists.");

        article.SetTags(await ArticleRules.ResolveTagsAsync(db, i.Tags, request.CurrentUserId, ct));
        db.Articles.Add(article);
        await db.SaveChangesAsync(ct);
        return await Reload(article.Id, ct);
    }

    private async Task<ServiceResult<ArticleDto>> Reload(int id, CancellationToken ct) =>
        ServiceResult<ArticleDto>.Ok(ArticleMap.Full(await db.Articles.WithRelations().FirstAsync(a => a.Id == id, ct)));
}

public class UpdateArticleCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateArticleCommand, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(UpdateArticleCommand request, CancellationToken ct)
    {
        var article = await db.Articles.WithRelations().FirstOrDefaultAsync(a => a.Id == request.Id, ct);
        if (article is null)
            return ServiceResult<ArticleDto>.NotFound("Article not found.");

        if (article.IntegrationClient != null)
            return ServiceResult<ArticleDto>.Conflict("Integration article is managed through its approved lifecycle.");
        var i = request.Input;
        if (await ArticleRules.CheckAuthorAsync(db, i.AuthorId, ct) is { } authorError)
            return ServiceResult<ArticleDto>.Failed(authorError);

        article.Update(i.ToContent(), request.CurrentUserId);
        if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == article.Slug && a.Id != article.Id, ct))
            return ServiceResult<ArticleDto>.Failed("Slug already exists.");

        article.SetTags(await ArticleRules.ResolveTagsAsync(db, i.Tags, request.CurrentUserId, ct));
        await db.SaveChangesAsync(ct);
        var fresh = await db.Articles.WithRelations().FirstAsync(a => a.Id == article.Id, ct);
        return ServiceResult<ArticleDto>.Ok(ArticleMap.Full(fresh));
    }
}

public class DeleteArticleCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteArticleCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteArticleCommand request, CancellationToken ct)
    {
        var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == request.Id, ct);
        if (article is null)
            return ServiceResult<object>.NotFound("Article not found.");
        if (article.IntegrationClient != null)
            return ServiceResult<object>.Conflict("Integration article is managed through its approved lifecycle.");
        article.Retire(request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class UploadArticleThumbnailCommandHandler(ISiteMediaStore media)
    : IRequestHandler<UploadArticleThumbnailCommand, ServiceResult<ArticleThumbnailDto>>
{
    public const string Folder = "articles";

    public async Task<ServiceResult<ArticleThumbnailDto>> Handle(UploadArticleThumbnailCommand request, CancellationToken ct)
    {
        var error = SiteImageRules.Validate(request.Image.FileName, request.Image.Length);
        if (error is not null)
            return ServiceResult<ArticleThumbnailDto>.Failed(error);
        try
        {
            var path = await media.SaveImageAsync(Folder, request.Image, ct);
            return ServiceResult<ArticleThumbnailDto>.Ok(new ArticleThumbnailDto(path));
        }
        catch (DomainException ex)
        {
            return ServiceResult<ArticleThumbnailDto>.Failed(ex.Message);
        }
    }
}
