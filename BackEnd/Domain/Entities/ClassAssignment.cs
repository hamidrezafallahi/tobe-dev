using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 — class assignment (P035).</summary>
public class ClassAssignment : BaseEntity
{
    public const int TitleMaxLength = 200;
    public const int InstructionsMaxLength = 4000;

    private ClassAssignment() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int? ModuleId { get; private set; }
    public ClassModule? Module { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Instructions { get; private set; }
    public DateTime DueAtUtc { get; private set; }
    public int MaxScore { get; private set; }
    public bool AllowLate { get; private set; }
    public SubmissionType SubmissionType { get; private set; }
    public int CreatedByTeacherUserId { get; private set; }
    public User CreatedByTeacher { get; private set; } = null!;
    public ICollection<AssignmentSubmission> Submissions { get; private set; } = new List<AssignmentSubmission>();

    public static ClassAssignment Create(
        int classId,
        string title,
        DateTime dueAtUtc,
        int maxScore,
        SubmissionType submissionType,
        int createdByTeacherUserId,
        string? instructions = null,
        bool allowLate = false,
        int? moduleId = null,
        int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Assignment title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException("Assignment title is too long.");
        if (instructions?.Length > InstructionsMaxLength)
            throw new DomainException("Instructions are too long.");
        if (maxScore <= 0)
            throw new DomainException("Max score must be positive.");
        if (createdByTeacherUserId <= 0)
            throw new DomainException("Teacher is required.");
        if (moduleId is <= 0)
            throw new DomainException("Module is invalid.");

        var assignment = new ClassAssignment
        {
            ClassId = classId,
            ModuleId = moduleId,
            Title = title.Trim(),
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
            DueAtUtc = DateTime.SpecifyKind(dueAtUtc, DateTimeKind.Utc),
            MaxScore = maxScore,
            AllowLate = allowLate,
            SubmissionType = submissionType,
            CreatedByTeacherUserId = createdByTeacherUserId
        };
        assignment.MarkCreated(currentUserId ?? createdByTeacherUserId);
        return assignment;
    }

    public void Update(
        string title,
        DateTime dueAtUtc,
        int maxScore,
        SubmissionType submissionType,
        string? instructions,
        bool allowLate,
        int? moduleId,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Assignment title is required.");
        if (title.Trim().Length > TitleMaxLength)
            throw new DomainException("Assignment title is too long.");
        if (instructions?.Length > InstructionsMaxLength)
            throw new DomainException("Instructions are too long.");
        if (maxScore <= 0)
            throw new DomainException("Max score must be positive.");
        if (moduleId is <= 0)
            throw new DomainException("Module is invalid.");

        Title = title.Trim();
        Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
        DueAtUtc = DateTime.SpecifyKind(dueAtUtc, DateTimeKind.Utc);
        MaxScore = maxScore;
        SubmissionType = submissionType;
        AllowLate = allowLate;
        ModuleId = moduleId;
        MarkUpdated(currentUserId);
    }
}
