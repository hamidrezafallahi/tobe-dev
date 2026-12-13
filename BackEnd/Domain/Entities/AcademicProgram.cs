using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN Program — named AcademicProgram to avoid clashing with the host Program type.</summary>
public class AcademicProgram : BaseEntity
{
    private AcademicProgram() { }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    // Public marketing content belongs to the program, not to an operational Course.
    public string? PublicLanguage { get; private set; }
    public string? PublicShortDescription { get; private set; }
    public string? PublicDescription { get; private set; }
    public string? PublicHighlights { get; private set; }
    public string? PublicAudience { get; private set; }
    public string? PublicImageUrl { get; private set; }
    public bool PublicIsPublished { get; private set; }
    public int PublicSortOrder { get; private set; }

    public ICollection<CourseClass> Classes { get; private set; } = new List<CourseClass>();
    public ICollection<Course> Courses { get; private set; } = new List<Course>();

    public static AcademicProgram Create(
        string name,
        string code,
        string? description = null,
        int? currentUserId = null)
    {
        Validate(name, code);
        var program = new AcademicProgram
        {
            Name = name.Trim(),
            Code = NormalizeCode(code),
            Description = NormalizeOptional(description)
        };
        program.MarkCreated(currentUserId);
        return program;
    }

    public void Update(string name, string code, string? description, bool isActive, int? currentUserId = null)
    {
        Validate(name, code);
        Name = name.Trim();
        Code = NormalizeCode(code);
        Description = NormalizeOptional(description);
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }

    public void UpdatePublicProfile(string? language, string? shortDescription, string? description,
        string? highlights, string? audience, string? imageUrl, bool isPublished, int sortOrder,
        int? currentUserId = null)
    {
        var normalizedLanguage = TeacherProfile.Limit(language, 60, "Language");
        if (isPublished && normalizedLanguage is null)
            throw new DomainException("Language is required to publish a program.");
        if (isPublished && !IsActive)
            throw new DomainException("An inactive program cannot be published.");
        if (sortOrder < 0)
            throw new DomainException("Sort order cannot be negative.");
        var summary = TeacherProfile.Limit(shortDescription, 500, "Short description");
        var detail = TeacherProfile.Limit(description, 8000, "Description");
        var points = TeacherProfile.Limit(highlights?.Replace("\r", string.Empty), 2000, "Highlights");
        var target = TeacherProfile.Limit(audience, 1000, "Audience");
        var image = PublicUrl.Normalize(imageUrl, 500);
        PublicLanguage = normalizedLanguage;
        PublicShortDescription = summary;
        PublicDescription = detail;
        PublicHighlights = points;
        PublicAudience = target;
        PublicImageUrl = image;
        PublicIsPublished = isPublished;
        PublicSortOrder = sortOrder;
        MarkUpdated(currentUserId);
    }

    private static void Validate(string name, string code)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Program name is required.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Program code is required.");
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
