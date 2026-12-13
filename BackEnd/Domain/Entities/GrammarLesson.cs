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
    public int LanguageId { get; private set; } = ContentLanguage.EnglishId;
    public bool IsPublished { get; private set; }
    /// <summary>Catalog course whose classes teach this structure ("practise it in class").</summary>
    public int? RelatedCourseId { get; private set; }
    public Course? RelatedCourse { get; private set; }
    // Reviewed transitional association; legacy link remains until public consumer cutover.
    public int? RelatedProgramId { get; private set; }
    public AcademicProgram? RelatedProgram { get; private set; }

    public ICollection<GrammarPracticeQuestion> PracticeQuestions { get; private set; } = new List<GrammarPracticeQuestion>();

    public static GrammarLesson Create(
        string title,
        string slug,
        string summary,
        string level,
        string? contentHtml = null,
        string? contentMd = null,
        string? pdfPath = null,
        bool isPublished = false,
        int? currentUserId = null,
        int? languageId = null)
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
            LanguageId = languageId ?? ContentLanguage.EnglishId,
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
        int? currentUserId = null,
        int? languageId = null)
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
        LanguageId = languageId ?? LanguageId;
        IsPublished = isPublished;
        MarkUpdated(currentUserId);
    }

    public void SetRelatedCourse(int? courseId, int? currentUserId = null)
    {
        var next = courseId is > 0 ? courseId : null;
        if (next != RelatedCourseId)
        {
            RelatedProgramId = null;
            RelatedProgram = null;
        }
        RelatedCourseId = next;
        MarkUpdated(currentUserId);
    }

    /// <summary>Assign the explicitly reviewed Program. Existing legacy associations are retained
    /// until coordinated data cutover. The application validates ownership and language.</summary>
    public void SetRelatedProgram(AcademicProgram? program, int? currentUserId = null)
    {
        if (program is not null && (program.Id <= 0 || !program.IsActive || program.IsDeleted))
            throw new DomainException("Related program is invalid.");
        if (program is null && RelatedCourseId.HasValue)
            throw new DomainException("Review the legacy course association before clearing its program.");
        if (RelatedProgramId == program?.Id) return;
        RelatedProgramId = program?.Id;
        RelatedProgram = program;
        MarkUpdated(currentUserId);
    }

    public const int MaxPracticeQuestions = 10;

    /// <summary>Replace the inline practice questions shown at the end of the lesson.</summary>
    public void ReplacePractice(
        IReadOnlyList<(string Prompt, IReadOnlyList<string> Options, int CorrectIndex, string? Explanation)> questions,
        int? currentUserId = null)
    {
        if (questions.Count > MaxPracticeQuestions)
            throw new DomainException($"A lesson can have at most {MaxPracticeQuestions} practice questions.");
        // Validate every replacement before modifying the existing collection.
        var replacements = questions.Select((q, i) => GrammarPracticeQuestion.Create(
            Id, i, q.Prompt, q.Options, q.CorrectIndex, q.Explanation, currentUserId)).ToArray();
        foreach (var existing in PracticeQuestions.Where(q => !q.IsDeleted).ToList())
            existing.Delete(currentUserId);
        foreach (var question in replacements)
            PracticeQuestions.Add(question);
        MarkUpdated(currentUserId);
    }

    /// <summary>Approximate reading time (≈ 180 words per minute, minimum one minute).</summary>
    public int ReadMinutes()
    {
        var text = ContentMd ?? ContentHtml ?? Summary;
        var words = Regex.Matches(text ?? string.Empty, @"\S+").Count;
        return Math.Max(1, (int)Math.Ceiling(words / 180.0));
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
