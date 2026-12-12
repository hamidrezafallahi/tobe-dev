using LanguageInstitute.Application.Features.ContentLanguages;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Capabilities.PublicContent;

// Transport-independent, bounded, public projections. Never return EF entities or administrative DTOs.
public sealed record DiscoveryResult<T>(bool Ok, string? Error, T? Data) where T : class;
public sealed record DiscoveryPage<T>(IReadOnlyList<T> Records, int? NextAfterId);
public sealed record ArticleCard(int Id, string Slug, string Title, string Excerpt);
public sealed record GrammarCard(int Id, string Slug, string Title, string Summary, string Level, int LanguageId);
public sealed record GrammarPart(int Id, string Slug, string Title, string Summary, string Level,
    int LanguageId, string Format, string Body, int Offset, int? NextOffset);

public sealed record SearchPublicArticles(string? Query, string Locale, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<ArticleCard>>>;
public sealed record ListPublicGrammar(string? Query, int? LanguageId, string? Level, int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<GrammarCard>>>;
public sealed record GetPublicGrammar(string Slug, int Offset) : IRequest<DiscoveryResult<GrammarPart>>;
public sealed record ListPublicContentLanguages(int AfterId, int Limit)
    : IRequest<DiscoveryResult<DiscoveryPage<ContentLanguageDto>>>;

internal static class DiscoveryRules
{
    internal static bool Page(int afterId, int limit) => afterId >= 0 && limit is >= 1 and <= 20;
    internal static bool Text(string? text, int max) => text is null ||
        (text.Length <= max && !text.Any(char.IsControl));

    internal static DiscoveryResult<T> Invalid<T>() where T : class => new(false, "invalid", null);

    internal static DiscoveryResult<DiscoveryPage<T>> PageOf<T>(List<T> rows, int limit, Func<T, int> id)
    {
        var next = rows.Count > limit ? (int?)id(rows[limit - 1]) : null;
        return new(true, null, new(rows.Take(limit).ToArray(), next));
    }

    // Do not split UTF-16 surrogate pairs in display excerpts.
    internal static string Clip(string text, int max)
    {
        if (text.Length <= max) return text;
        var end = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
        return text[..end];
    }
}

public sealed class SearchPublicArticlesHandler(IUnitOfWork db)
    : IRequestHandler<SearchPublicArticles, DiscoveryResult<DiscoveryPage<ArticleCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<ArticleCard>>> Handle(SearchPublicArticles request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Query, 100) ||
            request.Locale is not ("fa" or "en"))
            return DiscoveryRules.Invalid<DiscoveryPage<ArticleCard>>();

        var query = db.Articles.AsNoTracking().Where(a => a.IsPublished && !a.IsDeleted && a.Id > request.AfterId);
        var term = request.Query?.Trim().ToLowerInvariant();
        var fa = request.Locale == "fa";
        // Search the selected language and public slug; never load/search unpublished bodies.
        if (!string.IsNullOrEmpty(term))
            query = query.Where(a => a.Slug.Contains(term) ||
                (fa ? a.TitleFa.ToLower().Contains(term) : a.TitleEn.ToLower().Contains(term)));
        if (!fa) query = query.Where(a => a.TitleEn != "");
        var rows = await query.OrderBy(a => a.Id).Take(request.Limit + 1)
            .Select(a => new ArticleCard(a.Id, a.Slug, fa ? a.TitleFa : a.TitleEn,
                fa ? (a.ExcerptFa ?? a.IntroFa) : (a.ExcerptEn ?? a.IntroEn)))
            .ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(a => a with { Excerpt = DiscoveryRules.Clip(a.Excerpt, 160) }).ToList(),
            request.Limit, a => a.Id);
    }
}

public sealed class ListPublicGrammarHandler(IUnitOfWork db)
    : IRequestHandler<ListPublicGrammar, DiscoveryResult<DiscoveryPage<GrammarCard>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<GrammarCard>>> Handle(ListPublicGrammar request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit) || !DiscoveryRules.Text(request.Query, 100) ||
            !DiscoveryRules.Text(request.Level, 32) || request.LanguageId is <= 0 ||
            (request.Level is not null && string.IsNullOrWhiteSpace(request.Level)))
            return DiscoveryRules.Invalid<DiscoveryPage<GrammarCard>>();

        var query = db.GrammarLessons.AsNoTracking().Where(l => l.IsPublished && !l.IsDeleted && l.Id > request.AfterId);
        if (request.LanguageId is int languageId) query = query.Where(l => l.LanguageId == languageId);
        var level = request.Level?.Trim().ToLowerInvariant();
        if (level is not null) query = query.Where(l => l.Level.ToLower() == level);
        var term = request.Query?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(l => l.Title.ToLower().Contains(term) || l.Slug.Contains(term) || l.Summary.ToLower().Contains(term));

        var rows = await query.OrderBy(l => l.Id).Take(request.Limit + 1)
            .Select(l => new GrammarCard(l.Id, l.Slug, l.Title, l.Summary, l.Level, l.LanguageId))
            .ToListAsync(ct);
        return DiscoveryRules.PageOf(rows.Select(l => l with { Summary = DiscoveryRules.Clip(l.Summary, 500) }).ToList(),
            request.Limit, l => l.Id);
    }
}

public sealed class GetPublicGrammarHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicGrammar, DiscoveryResult<GrammarPart>>
{
    public async Task<DiscoveryResult<GrammarPart>> Handle(GetPublicGrammar request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Slug) || request.Slug.Length > 200 ||
            request.Slug.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')) ||
            request.Offset < 0)
            return DiscoveryRules.Invalid<GrammarPart>();

        // Only one lesson; no navigation scan, course join, PDF path or practice-question payload.
        var lesson = await db.GrammarLessons.AsNoTracking()
            .Where(l => l.Slug == request.Slug && l.IsPublished && !l.IsDeleted)
            .Select(l => new { l.Id, l.Slug, l.Title, l.Summary, l.Level, l.LanguageId, l.ContentMd, l.ContentHtml })
            .SingleOrDefaultAsync(ct);
        if (lesson is null) return new(false, "not_found", null);
        var markdown = !string.IsNullOrWhiteSpace(lesson.ContentMd);
        var html = !markdown && !string.IsNullOrWhiteSpace(lesson.ContentHtml);
        var body = markdown ? lesson.ContentMd! : html ? lesson.ContentHtml! : lesson.Summary;
        var offset = request.Offset;
        if (offset > body.Length || (offset < body.Length && char.IsLowSurrogate(body[offset])))
            return DiscoveryRules.Invalid<GrammarPart>();
        var part = DiscoveryRules.Clip(body.Substring(offset, Math.Min(4000, body.Length - offset)), 4000);
        // Substring may already end on a high surrogate; trim before advancing cursor.
        if (part.Length > 0 && char.IsHighSurrogate(part[^1])) part = part[..^1];
        var end = offset + part.Length;
        return new(true, null, new(lesson.Id, lesson.Slug, lesson.Title, DiscoveryRules.Clip(lesson.Summary, 500),
            lesson.Level, lesson.LanguageId, markdown ? "markdown" : html ? "html" : "text",
            part, offset, end < body.Length ? end : null));
    }
}

public sealed class ListPublicContentLanguagesHandler(IUnitOfWork db)
    : IRequestHandler<ListPublicContentLanguages, DiscoveryResult<DiscoveryPage<ContentLanguageDto>>>
{
    public async Task<DiscoveryResult<DiscoveryPage<ContentLanguageDto>>> Handle(ListPublicContentLanguages request, CancellationToken ct)
    {
        if (!DiscoveryRules.Page(request.AfterId, request.Limit))
            return DiscoveryRules.Invalid<DiscoveryPage<ContentLanguageDto>>();
        var rows = await db.ContentLanguages.AsNoTracking().Where(l => l.Id > request.AfterId)
            .OrderBy(l => l.Id).Take(request.Limit + 1).Select(l => new ContentLanguageDto(l.Id, l.Name)).ToListAsync(ct);
        return DiscoveryRules.PageOf(rows, request.Limit, l => l.Id);
    }
}
