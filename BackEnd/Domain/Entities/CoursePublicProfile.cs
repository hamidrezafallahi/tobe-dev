using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — marketing details for a catalog Course (one per course).
/// Kept separate from Course so the operational catalog and its APIs stay unchanged.
/// </summary>
public class CoursePublicProfile : BaseEntity
{
    public const int LanguageMaxLength = 60;
    public const int ShortDescriptionMaxLength = 500;
    public const int DescriptionMaxLength = 8000;
    public const int HighlightsMaxLength = 2000;
    public const int AudienceMaxLength = 1000;
    public const int ImageUrlMaxLength = 500;

    private CoursePublicProfile() { }

    public int CourseId { get; private set; }
    public Course Course { get; private set; } = null!;
    public string Language { get; private set; } = string.Empty;
    public string? ShortDescription { get; private set; }
    public string? Description { get; private set; }
    /// <summary>One highlight per line.</summary>
    public string? Highlights { get; private set; }
    public string? Audience { get; private set; }
    public string? ImageUrl { get; private set; }
    public TeachingModes TeachingModes { get; private set; }
    public bool IsPublished { get; private set; }
    public int SortOrder { get; private set; }

    public static CoursePublicProfile Create(
        int courseId,
        string language,
        string? shortDescription,
        string? description,
        string? highlights,
        string? audience,
        string? imageUrl,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder = 0,
        int? currentUserId = null)
    {
        if (courseId <= 0)
            throw new DomainException("Course is required.");
        var profile = new CoursePublicProfile { CourseId = courseId };
        profile.Apply(language, shortDescription, description, highlights, audience, imageUrl, teachingModes, isPublished, sortOrder);
        profile.MarkCreated(currentUserId);
        return profile;
    }

    public void Update(
        string language,
        string? shortDescription,
        string? description,
        string? highlights,
        string? audience,
        string? imageUrl,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder,
        int? currentUserId = null)
    {
        Apply(language, shortDescription, description, highlights, audience, imageUrl, teachingModes, isPublished, sortOrder);
        MarkUpdated(currentUserId);
    }

    public IReadOnlyList<string> HighlightList =>
        string.IsNullOrWhiteSpace(Highlights)
            ? []
            : Highlights.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void Apply(
        string language,
        string? shortDescription,
        string? description,
        string? highlights,
        string? audience,
        string? imageUrl,
        TeachingModes teachingModes,
        bool isPublished,
        int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(language))
            throw new DomainException("Language is required.");
        if (language.Trim().Length > LanguageMaxLength)
            throw new DomainException($"Language must be at most {LanguageMaxLength} characters.");
        if ((int)teachingModes < 0 || (int)teachingModes > (int)(TeachingModes.Online | TeachingModes.Private | TeachingModes.SemiPrivate | TeachingModes.Group | TeachingModes.InPerson))
            throw new DomainException("Teaching modes are invalid.");

        Language = language.Trim();
        ShortDescription = TeacherProfile.Limit(shortDescription, ShortDescriptionMaxLength, "Short description");
        Description = TeacherProfile.Limit(description, DescriptionMaxLength, "Description");
        Highlights = TeacherProfile.Limit(highlights?.Replace("\r", string.Empty), HighlightsMaxLength, "Highlights");
        Audience = TeacherProfile.Limit(audience, AudienceMaxLength, "Audience");
        ImageUrl = PublicUrl.Normalize(imageUrl, ImageUrlMaxLength);
        TeachingModes = teachingModes;
        IsPublished = isPublished;
        SortOrder = sortOrder;
    }
}
