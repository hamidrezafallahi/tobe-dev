using System.Text.RegularExpressions;
using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// A blog article on the public site (/articles). Same fields and table shape as the Blog entity of luca-dev:
/// bilingual title / intro / content / conclusion / excerpt / meta description / meta keywords, a slug, a thumbnail,
/// an author (FK to User) and tags through the ArticleTags join table. Bodies are written in Markdown in the panel.
/// Only published articles are listed, rendered and put in the sitemap.
/// </summary>
public class Article : BaseEntity
{
    public const int TitleMaxLength = 200;
    public const int IntroMaxLength = 1000;
    public const int ConclusionMaxLength = 2000;
    public const int ExcerptMaxLength = 160;
    public const int MetaDescriptionMaxLength = 160;
    public const int MetaKeywordsMaxLength = 250;
    public const int SlugMaxLength = 200;
    public const int ThumbnailMaxLength = 500;
    public const int MaxTags = 15;

    private Article() { }

    // ===== Persian content =====
    public string TitleFa { get; private set; } = string.Empty;
    public string IntroFa { get; private set; } = string.Empty;
    /// <summary>Main body (Markdown).</summary>
    public string ContentFa { get; private set; } = string.Empty;
    public string ConclusionFa { get; private set; } = string.Empty;
    public string? ExcerptFa { get; private set; }

    // ===== English content =====
    public string TitleEn { get; private set; } = string.Empty;
    public string IntroEn { get; private set; } = string.Empty;
    public string ContentEn { get; private set; } = string.Empty;
    public string ConclusionEn { get; private set; } = string.Empty;
    public string? ExcerptEn { get; private set; }

    // ===== SEO meta =====
    public string? MetaDescriptionFa { get; private set; }
    public string? MetaDescriptionEn { get; private set; }
    public string? MetaKeywordsFa { get; private set; }
    public string? MetaKeywordsEn { get; private set; }

    // ===== Other =====
    public string Slug { get; private set; } = string.Empty;
    /// <summary>Root-relative (/uploads/…) or absolute https URL of the thumbnail / cover image.</summary>
    public string? ThumbnailFile { get; private set; }

    /// <summary>Author (a staff/teacher user). Null only for articles written before authors were linked.</summary>
    public int? AuthorId { get; private set; }
    public User? Author { get; private set; }

    public ICollection<ArticleTag> ArticleTags { get; private set; } = new List<ArticleTag>();

    // Durable workload receipt on the existing article row: content and receipt commit atomically.
    public string? IntegrationClient { get; private set; }
    public string? IntegrationDraftKey { get; private set; }
    public string? IntegrationContentId { get; private set; }
    public string? IntegrationIntentId { get; private set; }
    public string? IntegrationContentHash { get; private set; }
    public string? IntegrationRequestHash { get; private set; }
    public string? IntegrationSnapshotHash { get; private set; }
    public string? IntegrationPublishKey { get; private set; }
    public string? IntegrationApprovalId { get; private set; }
    public string? IntegrationPublishHash { get; private set; }
    public string? IntegrationPublicUrl { get; private set; }
    public int? IntegrationRevision { get; private set; }
    public long? IntegrationDraftVersion { get; private set; }
    // Imported slug remains part of the immutable signed snapshot after a public URL transfer.
    public string? IntegrationImportedSlug { get; private set; }
    public int? IntegrationReplacesArticleId { get; private set; }
    public int? IntegrationSupersededByArticleId { get; private set; }
    public DateTime? IntegrationUnpublishedAt { get; private set; }
    public int? IntegrationUnpublishedBy { get; private set; }

    public string IntegrationArchiveSlug() => $"studio-retired-{Id}-{IntegrationSnapshotHash![..16]}";

    public void SupersedeIntegration(int successorId)
    {
        if (IntegrationClient == null || IntegrationPublishKey == null || !IsPublished || IsDeleted ||
            IntegrationSupersededByArticleId != null || IntegrationUnpublishedAt != null || successorId <= 0 || successorId == Id)
            throw new DomainException("Only a live integration revision can be superseded.");
        IntegrationImportedSlug ??= Slug;
        IntegrationSupersededByArticleId = successorId;
        Slug = IntegrationArchiveSlug();
        SetPublished(false);
        MarkUpdated(AuthorId);
    }

    public void PublishIntegrationRevision(string key, string approvalId, string requestHash, string url,
        int? replacedArticleId, string publicSlug)
    {
        if (IntegrationClient == null || IntegrationDraftKey?.StartsWith("revision-", StringComparison.Ordinal) != true ||
            IsPublished || IntegrationPublishKey != null || IntegrationSupersededByArticleId != null ||
            IntegrationUnpublishedAt != null || replacedArticleId == Id || NormalizeSlug(publicSlug) != publicSlug)
            throw new DomainException("Only an unchanged managed revision can be published.");
        if (publicSlug != Slug)
        {
            IntegrationImportedSlug = Slug;
            Slug = publicSlug;
        }
        IntegrationReplacesArticleId = replacedArticleId;
        PublishIntegration(key, approvalId, requestHash, url);
    }

    // Human emergency operation only; approval and historical receipt are retained.
    public void EmergencyUnpublishIntegration(int directorId)
    {
        if (directorId <= 0 || IntegrationClient == null || IntegrationPublishKey == null ||
            !IsPublished || IsDeleted || IntegrationSupersededByArticleId != null || IntegrationUnpublishedAt != null)
            throw new DomainException("Only a live integration article can be unpublished.");
        IntegrationUnpublishedAt = DateTime.UtcNow;
        IntegrationUnpublishedBy = directorId;
        SetPublished(false);
        MarkUpdated(directorId);
    }

    public void BindIntegration(string client, string draftKey, string contentId, int revision,
        string intentId, string contentHash, string requestHash, string snapshotHash, long draftVersion)
    {
        if (IntegrationClient != null || IsPublished || IsDeleted || Id != 0)
            throw new DomainException("Only a new unpublished article can be bound.");
        IntegrationClient = client;
        IntegrationDraftKey = draftKey;
        IntegrationContentId = contentId;
        IntegrationRevision = revision;
        IntegrationIntentId = intentId;
        IntegrationContentHash = contentHash;
        IntegrationRequestHash = requestHash;
        IntegrationSnapshotHash = snapshotHash;
        IntegrationDraftVersion = draftVersion;
    }

    public void PublishIntegration(string publishKey, string approvalId, string publishHash, string publicUrl)
    {
        if (IntegrationClient == null || IntegrationPublishKey != null || IsPublished || IsDeleted)
            throw new DomainException("Article is not an unpublished integration draft.");
        IntegrationPublishKey = publishKey;
        IntegrationApprovalId = approvalId;
        IntegrationPublishHash = publishHash;
        IntegrationPublicUrl = publicUrl;
        SetPublished(true);
        MarkUpdated(AuthorId);
    }

    public bool IsPublished { get; private set; }
    /// <summary>Set the first time the article is published; kept when it is edited later.</summary>
    public DateTime? PublishedAt { get; private set; }

    public static Article Create(ArticleContent content, int? currentUserId = null)
    {
        var article = new Article();
        article.Set(content);
        article.SetPublished(content.IsPublished);
        article.MarkCreated(currentUserId);
        return article;
    }

    public void Update(ArticleContent content, int? currentUserId = null)
    {
        if (IntegrationClient != null) throw new DomainException("Use the approved integration lifecycle.");
        Set(content);
        SetPublished(content.IsPublished);
        MarkUpdated(currentUserId);
    }

    /// <summary>Replaces the article's tags (duplicates are ignored).</summary>
    public void SetTags(IEnumerable<Tag> tags)
    {
        if (IntegrationClient != null) throw new DomainException("Use the approved integration lifecycle.");
        var wanted = tags.DistinctBy(t => t.Slug).ToList();
        if (wanted.Count > MaxTags)
            throw new DomainException($"An article can have at most {MaxTags} tags.");

        foreach (var link in ArticleTags.Where(l => wanted.All(t => t.Slug != l.Tag.Slug)).ToList())
            ArticleTags.Remove(link);
        foreach (var tag in wanted.Where(t => ArticleTags.All(l => l.Tag.Slug != t.Slug)))
            ArticleTags.Add(ArticleTag.Create(this, tag));
    }

    /// <summary>Soft-deletes the article and frees its slug for a new one.</summary>
    public void Retire(int? currentUserId = null)
    {
        if (IntegrationClient != null) throw new DomainException("Use the approved integration lifecycle.");
        var suffix = $"-deleted-{Id}";
        Slug = (Slug.Length + suffix.Length > SlugMaxLength ? Slug[..(SlugMaxLength - suffix.Length)] : Slug) + suffix;
        IsPublished = false;
        Delete(currentUserId);
    }

    /// <summary>Excerpt for cards and the meta-description fallback: the excerpt, else the intro cut to 160 chars.</summary>
    public string GetExcerptFa() => Excerpt(ExcerptFa, IntroFa);

    public string GetExcerptEn() => Excerpt(ExcerptEn, IntroEn);

    /// <summary>Approximate reading time of the Persian text (≈ 180 words per minute, minimum one minute).</summary>
    public int ReadMinutes()
    {
        var words = Regex.Matches($"{IntroFa} {ContentFa} {ConclusionFa}", @"\S+").Count;
        return Math.Max(1, (int)Math.Ceiling(words / 180.0));
    }

    private static string Excerpt(string? excerpt, string intro)
    {
        if (!string.IsNullOrWhiteSpace(excerpt)) return excerpt;
        var plain = Regex.Replace(intro ?? string.Empty, @"[#*_`>\[\]]|\(https?://[^)]*\)", "").Trim();
        plain = Regex.Replace(plain, @"\s+", " ");
        return plain.Length > ExcerptMaxLength ? plain[..(ExcerptMaxLength - 1)].TrimEnd() + "…" : plain;
    }

    private void SetPublished(bool isPublished)
    {
        if (isPublished && PublishedAt is null)
            PublishedAt = DateTime.UtcNow;
        IsPublished = isPublished;
    }

    private void Set(ArticleContent c)
    {
        TitleFa = Required(c.TitleFa, "Persian title", TitleMaxLength);
        IntroFa = Required(c.IntroFa, "Persian intro", IntroMaxLength);
        if (string.IsNullOrWhiteSpace(c.ContentFa))
            throw new DomainException("Persian article body is required.");
        ContentFa = c.ContentFa.Trim();
        ConclusionFa = Optional(c.ConclusionFa, "Persian conclusion", ConclusionMaxLength) ?? string.Empty;
        ExcerptFa = Optional(c.ExcerptFa, "Persian excerpt", ExcerptMaxLength);
        MetaDescriptionFa = Optional(c.MetaDescriptionFa, "Persian meta description", MetaDescriptionMaxLength);
        MetaKeywordsFa = Keywords(c.MetaKeywordsFa, "Persian meta keywords");

        TitleEn = Optional(c.TitleEn, "English title", TitleMaxLength) ?? string.Empty;
        IntroEn = Optional(c.IntroEn, "English intro", IntroMaxLength) ?? string.Empty;
        ContentEn = c.ContentEn?.Trim() ?? string.Empty;
        ConclusionEn = Optional(c.ConclusionEn, "English conclusion", ConclusionMaxLength) ?? string.Empty;
        ExcerptEn = Optional(c.ExcerptEn, "English excerpt", ExcerptMaxLength);
        MetaDescriptionEn = Optional(c.MetaDescriptionEn, "English meta description", MetaDescriptionMaxLength);
        MetaKeywordsEn = Keywords(c.MetaKeywordsEn, "English meta keywords");

        Slug = NormalizeSlug(string.IsNullOrWhiteSpace(c.Slug) ? TitleFa : c.Slug);
        ThumbnailFile = Thumbnail(c.ThumbnailFile);

        if (c.AuthorId is null or <= 0)
            throw new DomainException("Author is required.");
        AuthorId = c.AuthorId;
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

    private static string? Thumbnail(string? value)
    {
        var url = Optional(value, "Thumbnail", ThumbnailMaxLength);
        if (url is null) return null;
        var ok = (url.StartsWith('/') && !url.StartsWith("//"))
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!ok || url.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'' or '<' or '>'))
            throw new DomainException("Thumbnail must be a site path (/uploads/…) or an https:// address.");
        return url;
    }

    /// <summary>Comma-separated keywords (Persian or Latin comma), trimmed and de-duplicated.</summary>
    private static string? Keywords(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var joined = string.Join(", ", value
            .Split([',', '،'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase));
        if (joined.Length > MetaKeywordsMaxLength)
            throw new DomainException($"{label} can be at most {MetaKeywordsMaxLength} characters.");
        return joined.Length == 0 ? null : joined;
    }

    /// <summary>Lower-case Latin or Persian letters, digits and single dashes (ZWNJ and spaces become dashes).</summary>
    public static string NormalizeSlug(string value, int maxLength = SlugMaxLength)
    {
        var slug = value.Trim().ToLowerInvariant()
            .Replace('‌', '-')
            .Replace('ي', 'ی')
            .Replace('ك', 'ک');
        slug = Regex.Replace(slug, @"[^a-z0-9؀-ۿ\s-]", "");
        slug = Regex.Replace(slug, @"[ً-ٰٟۖ-ۭ]", ""); // diacritics
        slug = Regex.Replace(slug, @"\s+", "-");
        slug = Regex.Replace(slug, @"-+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug is required.");
        if (slug.Length > maxLength)
            slug = slug[..maxLength].Trim('-');
        return slug;
    }
}

/// <summary>Everything the panel sends for an article (tags travel separately as names).</summary>
public sealed record ArticleContent(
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
    bool IsPublished);

/// <summary>A shared tag (same shape as luca-dev's Tag: name + unique slug).</summary>
public class Tag : BaseEntity
{
    public const int NameMaxLength = 100;
    public const int SlugMaxLength = 120;

    private Tag() { }

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public ICollection<ArticleTag> ArticleTags { get; private set; } = new List<ArticleTag>();

    public static Tag Create(string name, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Tag name is required.");
        var trimmed = Regex.Replace(name.Trim(), @"\s+", " ");
        if (trimmed.Length > NameMaxLength)
            throw new DomainException($"Tag name can be at most {NameMaxLength} characters.");
        var tag = new Tag { Name = trimmed, Slug = SlugOf(trimmed) };
        tag.MarkCreated(currentUserId);
        return tag;
    }

    public static string SlugOf(string name) => Article.NormalizeSlug(name, SlugMaxLength);
}

/// <summary>Join row between an article and a tag (luca-dev's BlogTag).</summary>
public class ArticleTag : BaseEntity
{
    private ArticleTag() { }

    public int ArticleId { get; private set; }
    public int TagId { get; private set; }
    public Article Article { get; private set; } = null!;
    public Tag Tag { get; private set; } = null!;

    internal static ArticleTag Create(Article article, Tag tag)
    {
        var link = new ArticleTag { Article = article, Tag = tag };
        if (article.Id > 0) link.ArticleId = article.Id;
        if (tag.Id > 0) link.TagId = tag.Id;
        link.MarkCreated(article.UpdatedBy ?? article.CreatedBy);
        return link;
    }
}
