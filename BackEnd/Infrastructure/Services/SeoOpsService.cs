using System.Text.Json;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class SeoOpsService(AppDbContext db, IHttpClientFactory clients, IndexNowService indexNow) : ISeoOpsService
{
    public async Task<IReadOnlyList<SeoSetting>> SettingsAsync(CancellationToken ct) =>
        await db.Set<SeoSetting>().AsNoTracking().OrderByDescending(x => x.Priority).ThenBy(x => x.Id).Take(1000).ToListAsync(ct);

    public async Task<SeoSetting?> ResolveAsync(string path, CancellationToken ct)
    {
        var normalized = SeoPublicRoutes.Normalize(path);
        if (normalized is null) return null;
        path = normalized;
        return (await SettingsAsync(ct)).Where(x => x.IsActive &&
            (x.RoutePath == path || x.MatchPrefix && x.RoutePath != "/" && path.StartsWith(x.RoutePath + "/", StringComparison.Ordinal)))
            .OrderByDescending(x => x.Priority).ThenByDescending(x => x.RoutePath.Length).ThenBy(x => x.Id).FirstOrDefault();
    }

    public async Task<SeoSetting> SaveAsync(SeoSetting input, CancellationToken ct)
    {
        if (!SeoPublicRoutes.IsPublicPath(input.RoutePath) || input.CanonicalPath is not null && !SeoPublicRoutes.IsPublicPath(input.CanonicalPath) ||
            input.TitleFa?.Length > 200 || input.TitleEn?.Length > 200 || input.DescriptionFa?.Length > 500 || input.DescriptionEn?.Length > 500 ||
            input.OgImageUrl?.Length > 500 || input.Priority is < -1000 or > 1000 ||
            input.OgImageUrl is not null && !(input.OgImageUrl.StartsWith("/uploads/", StringComparison.Ordinal) && !input.OgImageUrl.Contains('\\')))
            throw new ArgumentException("Invalid public SEO metadata. Images must use /uploads/.");
        input.RoutePath = SeoPublicRoutes.Normalize(input.RoutePath)!;
        if (input.CanonicalPath is not null) input.CanonicalPath = SeoPublicRoutes.Normalize(input.CanonicalPath);
        if (input.Id < 0 || await db.Set<SeoSetting>().AnyAsync(x => x.Id != input.Id && x.RoutePath == input.RoutePath && x.MatchPrefix == input.MatchPrefix, ct))
            throw new ArgumentException("A rule for this path and match mode already exists.");
        if (input.Id == 0 && await db.Set<SeoSetting>().CountAsync(ct) >= 1000)
            throw new ArgumentException("SEO rule limit reached.");
        var row = input.Id == 0 ? new SeoSetting() : await db.Set<SeoSetting>().SingleOrDefaultAsync(x => x.Id == input.Id, ct)
            ?? throw new KeyNotFoundException();
        if (input.Id == 0) db.Add(row);
        row.RoutePath = input.RoutePath; row.MatchPrefix = input.MatchPrefix;
        row.TitleFa = input.TitleFa; row.TitleEn = input.TitleEn;
        row.DescriptionFa = input.DescriptionFa; row.DescriptionEn = input.DescriptionEn;
        row.CanonicalPath = input.CanonicalPath; row.OgImageUrl = input.OgImageUrl;
        row.RobotsIndex = input.RobotsIndex; row.RobotsFollow = input.RobotsFollow;
        row.IsActive = input.IsActive; row.Priority = input.Priority; row.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var row = await db.Set<SeoSetting>().FindAsync([id], ct);
        if (row is null) return false;
        db.Remove(row); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IndexNowHistoryPage> IndexNowHistoryAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = db.IndexNowOutbox.AsNoTracking();
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var requested = rows.ToDictionary(row => row.Id, row => ParsePaths(row.PathsJson));
        var resolved = await IndexNowCatalogTargets.ResolveAsync(db, rows.Where(row => row.CompletedAtUtc is null)
            .SelectMany(row => requested[row.Id]), ct);
        var items = rows.Select(row =>
        {
            var paths = requested[row.Id];
            var targets = row.CompletedAtUtc is null ? paths.Select(path => resolved.GetValueOrDefault(path) ?? path) : paths;
            var status = row.CompletedAtUtc.HasValue ? row.ErrorCode is not null ? "rejected"
                : row.LastHttpStatus is 200 or 202 ? "accepted" : "completion_unknown"
                : row.LeaseId.HasValue && row.AvailableAtUtc > DateTime.UtcNow ? "processing"
                : row.ErrorCode is null ? "pending" : "retrying";
            return new IndexNowHistoryRow(row.Id, paths, IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl, targets),
                row.SubmittedUrlsJson is null ? null : ParsePaths(row.SubmittedUrlsJson), row.CreatedAtUtc,
                row.AvailableAtUtc, row.LastAttemptAtUtc, row.CompletedAtUtc, row.LeaseId, row.Attempts,
                row.ErrorCode, row.LastHttpStatus, status);
        }).ToArray();
        return new(page, pageSize, total, items);
    }

    private static string[] ParsePaths(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return [json]; }
    }

    public async Task<object?> ReportAsync(string kind, int take, int staleDays, int articleId, CancellationToken ct)
    {
        if (take is < 1 or > 30 || staleDays is < 7 or > 730) throw new ArgumentException("Invalid report limits.");
        var publicArticles = db.Articles.AsNoTracking().Where(x => x.IsPublished && x.IsActive);
        switch (kind)
        {
            case "inventory":
                return new { generatedAtUtc = DateTime.UtcNow, courses = await db.Courses.CountAsync(x => x.IsActive, ct),
                    teachers = await db.TeacherProfiles.CountAsync(x => x.IsPublished, ct), articles = await publicArticles.CountAsync(ct),
                    grammar = await db.GrammarLessons.CountAsync(x => x.IsPublished, ct), vocabulary = await db.VocabularyWords.CountAsync(x => x.IsPublished, ct),
                    pendingIndexNow = await db.IndexNowOutbox.CountAsync(x => x.CompletedAtUtc == null, ct),
                    rejectedIndexNow = await db.IndexNowOutbox.CountAsync(x => x.CompletedAtUtc != null && x.ErrorCode != null, ct),
                    retryingIndexNow = await db.IndexNowOutbox.CountAsync(x => x.CompletedAtUtc == null && x.Attempts > 1, ct) };
            case "education-metadata":
                return new {
                    courses = await db.Courses.AsNoTracking().Where(x => x.IsActive && (x.Description == null || x.Description.Length < 50))
                        .OrderBy(x => x.Id).Take(take).Select(x => new { x.Id, x.Name, x.Code, x.Description }).ToListAsync(ct),
                    teachers = await db.TeacherProfiles.AsNoTracking().Where(x => x.IsPublished && (x.Headline == null || x.Bio == null))
                        .OrderBy(x => x.Id).Take(take).Select(x => new { x.Id, x.Headline }).ToListAsync(ct)
                };
            case "metadata":
                return await publicArticles.Where(x => x.MetaDescriptionFa == null || x.MetaDescriptionFa.Length < 50 || x.TitleFa.Length > 65)
                    .OrderBy(x => x.Id).Take(take).Select(x => new { x.Id, x.Slug, x.TitleFa, x.MetaDescriptionFa }).ToListAsync(ct);
            case "refresh":
                var cutoff = DateTime.UtcNow.AddDays(-staleDays);
                return await publicArticles.Where(x => (x.UpdatedAt ?? x.CreatedAt) < cutoff)
                    .OrderBy(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                    .Select(x => new { x.Id, x.Slug, x.TitleFa, x.UpdatedAt, x.CreatedAt }).ToListAsync(ct);
            case "links":
                var source = await publicArticles.Include(x => x.ArticleTags).SingleOrDefaultAsync(x => x.Id == articleId, ct);
                if (source is null) return null;
                var tags = source.ArticleTags.Select(x => x.TagId).ToArray();
                var related = await publicArticles.Where(x => x.Id != articleId)
                    .OrderByDescending(x => x.ArticleTags.Count(t => tags.Contains(t.TagId))).ThenByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                    .Take(take).Select(x => new { x.Id, x.Slug, x.TitleFa }).ToListAsync(ct);
                return new { source = articleId, articles = related, courses = await db.Courses.AsNoTracking().Where(x => x.IsActive)
                    .OrderBy(x => x.Id).Take(Math.Min(take, 5)).Select(x => new { x.Id, x.Name }).ToListAsync(ct) };
            case "settings": return (await SettingsAsync(ct)).Take(take).ToArray();
            case "health": return await HealthAsync(ct);
            default: throw new ArgumentException("Unknown SEO report.");
        }
    }

    private async Task<object> HealthAsync(CancellationToken ct)
    {
        // Fixed canonical host, fixed paths, redirects disabled. Never a caller-provided probe URL.
        var checks = new List<object>();
        foreach (var path in new[] { "/", "/robots.txt", "/sitemap.xml", "/llms.txt", "/health" })
        {
            try
            {
                using var response = await clients.CreateClient("SeoHealth").GetAsync("https://2blanguage.com" + path, HttpCompletionOption.ResponseHeadersRead, ct);
                checks.Add(new { path, statusCode = (int)response.StatusCode, ok = response.IsSuccessStatusCode });
            }
            catch (HttpRequestException) { checks.Add(new { path, statusCode = 0, ok = false }); }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { checks.Add(new { path, statusCode = 0, ok = false }); }
        }
        return new { checkedAtUtc = DateTime.UtcNow, checks };
    }
}
