using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN Program — named AcademicProgram to avoid clashing with the host Program type.</summary>
public class AcademicProgram : BaseEntity
{
    private AcademicProgram() { }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string? Description { get; private set; }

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
