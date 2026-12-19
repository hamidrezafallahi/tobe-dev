using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Final educational catalog entity. A Course has many Classes.</summary>
public class Course : BaseEntity
{
    private Course() { }

    public const int NameMaxLength = 120;
    public const int CodeMaxLength = 40;
    public const int DescriptionMaxLength = 1000;

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ICollection<Class> Classes { get; private set; } = new List<Class>();

    public static Course Create(
        string name,
        string code,
        string? description = null,
        int? currentUserId = null)
    {
        Validate(name, code, description);
        var course = new Course
        {
            Name = name.Trim(),
            Code = NormalizeCode(code),
            Description = NormalizeOptional(description)
        };
        course.MarkCreated(currentUserId);
        return course;
    }

    public void Update(string name, string code, string? description, bool isActive, int? currentUserId = null)
    {
        Validate(name, code, description);
        Name = name.Trim();
        Code = NormalizeCode(code);
        Description = NormalizeOptional(description);
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }

    private static void Validate(string name, string code, string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > NameMaxLength)
            throw new DomainException($"Course name must be 1-{NameMaxLength} characters.");
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > CodeMaxLength)
            throw new DomainException($"Course code must be 1-{CodeMaxLength} characters.");
        if (description?.Length > DescriptionMaxLength)
            throw new DomainException($"Course description cannot exceed {DescriptionMaxLength} characters.");
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
