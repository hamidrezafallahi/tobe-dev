using System.Text.RegularExpressions;
using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// A blog article on the public site (/articles). Staff write it in Markdown in the panel; only published articles
/// are listed, rendered and put in the sitemap. The slug may be Persian or English (letters, digits and dashes).
/// </summary>
public class Article : BaseEntity
{
    public const int TitleMaxLength = 200;
    public const int SlugMaxLength = 220;
    public const int SummaryMaxLength = 1000;
    public const int MetaDescriptionMaxLength = 320;
    public const int CoverMaxLength = 500;
    public const int AuthorMaxLength = 120;
    public const int TagsMaxLength = 300;

    private Article() { }

    public string Title { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    /// <summary>Short intro shown on the list and used as the meta description when none is set.</summary>
    public string Summary { get; private set; } = string.Empty;
    public string ContentMd { get; private set; } = string.Empty;
    public string? MetaDescription { get; private set; }
    /// <summary>Root-relative or absolute https URL of the cover image.</summary>
    public string? CoverImageUrl { get; private set; }
    public string? AuthorName { get; private set; }
    /// <summary>Comma-separated keywords (shown as tags, used in JSON-LD).</summary>
    public string? Tags { get; private set; }
    public bool IsPublished { get; private set; }
    /// <summary>Set the first time the article is published; kept when it is edited later.</summary>
    public DateTime? PublishedAt { get; private set; }

    public static Article Create(
        string title,
        string? slug,
        string summary,
        string contentMd,
        string? metaDescription,
        string? coverImageUrl,
        string? authorName,
        string? tags,
        bool isPublished,
        int? currentUserId = null)
    {
        var article = new Article();
        article.Set(title, slug, summary, contentMd, metaDescription, coverImageUrl, authorName, tags);
        article.SetPublished(isPublished);
        article.MarkCreated(currentUserId);
        return article;
    }

    public void Update(
        string title,
        string? slug,
        string summary,
        string contentMd,
        string? metaDescription,
        string? coverImageUrl,
        string? authorName,
        string? tags,
        bool isPublished,
        int? currentUserId = null)
    {
        Set(title, slug, summary, contentMd, metaDescription, coverImageUrl, authorName, tags);
        SetPublished(isPublished);
        MarkUpdated(currentUserId);
    }

    /// <summary>Soft-deletes the article and frees its slug for a new one.</summary>
    public void Retire(int? currentUserId = null)
    {
        var suffix = $"-deleted-{Id}";
        Slug = (Slug.Length + suffix.Length > SlugMaxLength ? Slug[..(SlugMaxLength - suffix.Length)] : Slug) + suffix;
        IsPublished = false;
        Delete(currentUserId);
    }

    /// <summary>Approximate reading time (≈ 180 words per minute, minimum one minute).</summary>
    public int ReadMinutes()
    {
        var words = Regex.Matches(ContentMd ?? string.Empty, @"\S+").Count;
        return Math.Max(1, (int)Math.Ceiling(words / 180.0));
    }

    private void SetPublished(bool isPublished)
    {
        if (isPublished && PublishedAt is null)
            PublishedAt = DateTime.UtcNow;
        IsPublished = isPublished;
    }

    private void Set(
        string title,
        string? slug,
        string summary,
        string contentMd,
        string? metaDescription,
        string? coverImageUrl,
        string? authorName,
        string? tags)
    {
        Title = Required(title, "Title", TitleMaxLength);
        Summary = Required(summary, "Summary", SummaryMaxLength);
        if (string.IsNullOrWhiteSpace(contentMd))
            throw new DomainException("Article body is required.");
        ContentMd = contentMd.Trim();
        Slug = NormalizeSlug(string.IsNullOrWhiteSpace(slug) ? title : slug);
        MetaDescription = Optional(metaDescription, "Meta description", MetaDescriptionMaxLength);
        CoverImageUrl = Cover(coverImageUrl);
        AuthorName = Optional(authorName, "Author", AuthorMaxLength);
        Tags = NormalizeTags(tags);
    }

    private static string Required(string? value, string label, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{label} is required.");
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{label} can be at most {max} characters.");
        return trimmed;
    }

    private static string? Optional(string? value, string label, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainException($"{label} can be at most {max} characters.");
        return trimmed;
    }

    private static string? Cover(string? value)
    {
        var url = Optional(value, "Cover image", CoverMaxLength);
        if (url is null) return null;
        var ok = (url.StartsWith('/') && !url.StartsWith("//"))
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!ok || url.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'' or '<' or '>'))
            throw new DomainException("Cover image must be a site path (/uploads/…) or an https:// address.");
        return url;
    }

    private static string? NormalizeTags(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var parts = value.Split([',', '،'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var joined = string.Join(", ", parts);
        if (joined.Length > TagsMaxLength)
            throw new DomainException($"Tags can be at most {TagsMaxLength} characters.");
        return joined.Length == 0 ? null : joined;
    }

    /// <summary>Lower-case Latin or Persian letters, digits and single dashes (ZWNJ and spaces become dashes).</summary>
    public static string NormalizeSlug(string value)
    {
        var slug = value.Trim().ToLowerInvariant()
            .Replace('‌', '-')
            .Replace('ي', 'ی')
            .Replace('ك', 'ک');
        slug = Regex.Replace(slug, @"[^a-z0-9؀-ۿ\s-]", "");
        slug = Regex.Replace(slug, @"[ً-ٰٟۖ-ۭ]", ""); // diacritics
        slug = Regex.Replace(slug, @"\s+", "-");
        slug = Regex.Replace(slug, @"-+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug is required.");
        if (slug.Length > SlugMaxLength)
            slug = slug[..SlugMaxLength].Trim('-');
        return slug;
    }
}
