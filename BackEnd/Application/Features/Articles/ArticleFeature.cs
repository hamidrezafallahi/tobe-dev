using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Articles;

// ----- DTOs -----

/// <summary>An article on the public list (no body).</summary>
public record ArticleSummaryDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string? CoverImageUrl,
    string? AuthorName,
    string? Tags,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime? UpdatedAt,
    int ReadMinutes);

/// <summary>A whole article (public page and panel editor).</summary>
public record ArticleDto(
    int Id,
    string Title,
    string Slug,
    string Summary,
    string ContentMd,
    string? MetaDescription,
    string? CoverImageUrl,
    string? AuthorName,
    string? Tags,
    bool IsPublished,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int ReadMinutes);

/// <summary>Body of create/update requests.</summary>
public record ArticleInput(
    string Title,
    string? Slug,
    string Summary,
    string ContentMd,
    string? MetaDescription,
    string? CoverImageUrl,
    string? AuthorName,
    string? Tags,
    bool IsPublished);

internal static class ArticleMap
{
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static DateTime? Utc(DateTime? value) => value is null ? null : Utc(value.Value);

    public static ArticleSummaryDto Summary(Article a) => new(
        a.Id, a.Title, a.Slug, a.Summary, a.CoverImageUrl, a.AuthorName, a.Tags, a.IsPublished,
        Utc(a.PublishedAt), Utc(a.UpdatedAt), a.ReadMinutes());

    public static ArticleDto Full(Article a) => new(
        a.Id, a.Title, a.Slug, a.Summary, a.ContentMd, a.MetaDescription, a.CoverImageUrl, a.AuthorName, a.Tags,
        a.IsPublished, Utc(a.PublishedAt), Utc(a.CreatedAt), Utc(a.UpdatedAt), a.ReadMinutes());
}

// ----- queries -----

public record GetPublishedArticlesQuery : IRequest<ServiceResult<List<ArticleSummaryDto>>>;

public record GetArticleBySlugQuery(string Slug) : IRequest<ServiceResult<ArticleDto>>;

public record GetAllArticlesQuery : IRequest<ServiceResult<List<ArticleSummaryDto>>>;

public record GetArticleForEditQuery(int Id) : IRequest<ServiceResult<ArticleDto>>;

public class GetPublishedArticlesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublishedArticlesQuery, ServiceResult<List<ArticleSummaryDto>>>
{
    public async Task<ServiceResult<List<ArticleSummaryDto>>> Handle(GetPublishedArticlesQuery request, CancellationToken ct)
    {
        var rows = await db.Articles.Where(a => a.IsPublished)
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
        var article = await db.Articles.FirstOrDefaultAsync(a => a.Slug == slug && a.IsPublished, ct);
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
        var rows = await db.Articles
            .OrderBy(a => a.IsPublished).ThenByDescending(a => a.UpdatedAt ?? a.CreatedAt)
            .ToListAsync(ct);
        return ServiceResult<List<ArticleSummaryDto>>.Ok(rows.Select(ArticleMap.Summary).ToList());
    }
}

public class GetArticleForEditQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetArticleForEditQuery, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(GetArticleForEditQuery request, CancellationToken ct)
    {
        var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == request.Id, ct);
        return article is null
            ? ServiceResult<ArticleDto>.NotFound("Article not found.")
            : ServiceResult<ArticleDto>.Ok(ArticleMap.Full(article));
    }
}

// ----- commands -----

public record CreateArticleCommand(ArticleInput Input, int? CurrentUserId) : IRequest<ServiceResult<ArticleDto>>;

public record UpdateArticleCommand(int Id, ArticleInput Input, int? CurrentUserId) : IRequest<ServiceResult<ArticleDto>>;

public record DeleteArticleCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class CreateArticleCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateArticleCommand, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(CreateArticleCommand request, CancellationToken ct)
    {
        var i = request.Input;
        var article = Article.Create(i.Title, i.Slug, i.Summary, i.ContentMd, i.MetaDescription, i.CoverImageUrl,
            i.AuthorName, i.Tags, i.IsPublished, request.CurrentUserId);
        if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == article.Slug, ct))
            return ServiceResult<ArticleDto>.Failed("Slug already exists.");

        db.Articles.Add(article);
        await db.SaveChangesAsync(ct);
        return ServiceResult<ArticleDto>.Ok(ArticleMap.Full(article));
    }
}

public class UpdateArticleCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateArticleCommand, ServiceResult<ArticleDto>>
{
    public async Task<ServiceResult<ArticleDto>> Handle(UpdateArticleCommand request, CancellationToken ct)
    {
        var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == request.Id, ct);
        if (article is null)
            return ServiceResult<ArticleDto>.NotFound("Article not found.");

        var i = request.Input;
        article.Update(i.Title, i.Slug, i.Summary, i.ContentMd, i.MetaDescription, i.CoverImageUrl,
            i.AuthorName, i.Tags, i.IsPublished, request.CurrentUserId);
        if (await db.Articles.IgnoreQueryFilters().AnyAsync(a => a.Slug == article.Slug && a.Id != article.Id, ct))
            return ServiceResult<ArticleDto>.Failed("Slug already exists.");

        await db.SaveChangesAsync(ct);
        return ServiceResult<ArticleDto>.Ok(ArticleMap.Full(article));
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
        article.Retire(request.CurrentUserId);
        await db.SaveChangesAsync(ct);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
