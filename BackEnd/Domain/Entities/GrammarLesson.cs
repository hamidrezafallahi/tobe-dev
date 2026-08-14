using LanguageInstitute.Domain.Common;
using System.Text.RegularExpressions;

namespace LanguageInstitute.Domain.Entities;

public class GrammarLesson : BaseEntity
{
    private GrammarLesson() { }

    public string Title { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public string? ContentHtml { get; private set; }
    public string? ContentMd { get; private set; }
    public string? PdfPath { get; private set; }
    public string Level { get; private set; } = string.Empty;
    public bool IsPublished { get; private set; }

    public static GrammarLesson Create(
        string title,
        string slug,
        string summary,
        string level,
        string? contentHtml = null,
        string? contentMd = null,
        string? pdfPath = null,
        bool isPublished = false,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");
        if (string.IsNullOrWhiteSpace(summary))
            throw new DomainException("Summary is required.");
        if (string.IsNullOrWhiteSpace(level))
            throw new DomainException("Level is required.");

        var lesson = new GrammarLesson
        {
            Title = title.Trim(),
            Slug = NormalizeSlug(string.IsNullOrWhiteSpace(slug) ? title : slug),
            Summary = summary.Trim(),
            Level = level.Trim(),
            ContentHtml = contentHtml,
            ContentMd = contentMd,
            PdfPath = string.IsNullOrWhiteSpace(pdfPath) ? null : pdfPath.Trim(),
            IsPublished = isPublished
        };
        lesson.MarkCreated(currentUserId);
        return lesson;
    }

    public void Update(
        string title,
        string slug,
        string summary,
        string level,
        string? contentHtml,
        string? contentMd,
        string? pdfPath,
        bool isPublished,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");
        if (string.IsNullOrWhiteSpace(summary))
            throw new DomainException("Summary is required.");
        if (string.IsNullOrWhiteSpace(level))
            throw new DomainException("Level is required.");

        Title = title.Trim();
        Slug = NormalizeSlug(string.IsNullOrWhiteSpace(slug) ? title : slug);
        Summary = summary.Trim();
        Level = level.Trim();
        ContentHtml = contentHtml;
        ContentMd = contentMd;
        PdfPath = string.IsNullOrWhiteSpace(pdfPath) ? null : pdfPath.Trim();
        IsPublished = isPublished;
        MarkUpdated(currentUserId);
    }

    public void Publish(int? currentUserId = null)
    {
        IsPublished = true;
        MarkUpdated(currentUserId);
    }

    private static string NormalizeSlug(string value)
    {
        var slug = value.Trim().ToLowerInvariant();
        slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
        slug = Regex.Replace(slug, @"\s+", "-");
        slug = Regex.Replace(slug, @"-+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug is required.");
        return slug;
    }
}
