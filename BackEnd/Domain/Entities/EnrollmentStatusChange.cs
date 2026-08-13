using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Minimal audit row for enrollment status transitions (P017).</summary>
public class EnrollmentStatusChange : BaseEntity
{
    private EnrollmentStatusChange() { }

    public int EnrollmentId { get; private set; }
    public ClassEnrollment Enrollment { get; private set; } = null!;
    public EnrollmentStatus? FromStatus { get; private set; }
    public EnrollmentStatus ToStatus { get; private set; }
    public string? Note { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public static EnrollmentStatusChange Create(
        ClassEnrollment enrollment,
        EnrollmentStatus? from,
        EnrollmentStatus to,
        int? currentUserId,
        string? note)
    {
        var row = new EnrollmentStatusChange
        {
            Enrollment = enrollment,
            EnrollmentId = enrollment.Id,
            FromStatus = from,
            ToStatus = to,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            ChangedAt = DateTime.UtcNow
        };
        row.MarkCreated(currentUserId);
        return row;
    }
}
