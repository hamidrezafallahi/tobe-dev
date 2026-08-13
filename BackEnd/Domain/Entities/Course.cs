using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class Course : BaseEntity
{
    private Course() { }

    public int ProgramId { get; private set; }
    public AcademicProgram Program { get; private set; } = null!;
    public string Name { get; private set; } = string.Empty;
    public string LevelCode { get; private set; } = string.Empty;
    public int DefaultCapacity { get; private set; } = 10;
    public int? DefaultSessionCount { get; private set; }
    public int DefaultDurationMinutes { get; private set; } = 90;
    public string? SyllabusSummary { get; private set; }

    public static Course Create(
        int programId,
        string name,
        string levelCode,
        int defaultCapacity = 10,
        int? defaultSessionCount = null,
        int defaultDurationMinutes = 90,
        string? syllabusSummary = null,
        int? currentUserId = null)
    {
        Validate(programId, name, defaultCapacity, defaultSessionCount, defaultDurationMinutes);
        var course = new Course
        {
            ProgramId = programId,
            Name = name.Trim(),
            LevelCode = CefrLevels.Normalize(levelCode),
            DefaultCapacity = defaultCapacity,
            DefaultSessionCount = defaultSessionCount,
            DefaultDurationMinutes = defaultDurationMinutes,
            SyllabusSummary = NormalizeOptional(syllabusSummary)
        };
        course.MarkCreated(currentUserId);
        return course;
    }

    public void Update(
        string name,
        string levelCode,
        int defaultCapacity,
        int? defaultSessionCount,
        int defaultDurationMinutes,
        string? syllabusSummary,
        bool isActive,
        int? currentUserId = null)
    {
        Validate(ProgramId, name, defaultCapacity, defaultSessionCount, defaultDurationMinutes);
        Name = name.Trim();
        LevelCode = CefrLevels.Normalize(levelCode);
        DefaultCapacity = defaultCapacity;
        DefaultSessionCount = defaultSessionCount;
        DefaultDurationMinutes = defaultDurationMinutes;
        SyllabusSummary = NormalizeOptional(syllabusSummary);
        SetActive(isActive, currentUserId);
        MarkUpdated(currentUserId);
    }

    private static void Validate(
        int programId,
        string name,
        int defaultCapacity,
        int? defaultSessionCount,
        int defaultDurationMinutes)
    {
        if (programId <= 0)
            throw new DomainException("Program is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Course name is required.");
        if (defaultCapacity < 1 || defaultCapacity > 10)
            throw new DomainException("Default capacity must be between 1 and 10.");
        if (defaultSessionCount is < 1)
            throw new DomainException("Default session count must be at least 1.");
        if (defaultDurationMinutes < 15 || defaultDurationMinutes > 240)
            throw new DomainException("Default duration must be between 15 and 240 minutes.");
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
