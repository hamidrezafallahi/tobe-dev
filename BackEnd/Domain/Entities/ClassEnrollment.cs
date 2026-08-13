using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class ClassEnrollment : BaseEntity
{
    private ClassEnrollment() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public EnrollmentStatus Status { get; private set; } = EnrollmentStatus.Active;
    public DateTime EnrolledAt { get; private set; }
    public DateTime? ActivatedAt { get; private set; }
    public DateTime? DroppedAt { get; private set; }
    public string? Notes { get; private set; }

    public ICollection<EnrollmentStatusChange> StatusChanges { get; private set; } = new List<EnrollmentStatusChange>();

    public bool CountsTowardCapacity => Status == EnrollmentStatus.Active;
    public bool CanJoinLiveSession => Status == EnrollmentStatus.Active;

    /// <summary>
    /// Default Active (Activate-on-pay not required yet). Pass PendingPayment for Staff-activated flow.
    /// </summary>
    public static ClassEnrollment Create(
        int classId,
        int studentUserId,
        int? currentUserId = null,
        EnrollmentStatus initialStatus = EnrollmentStatus.Active,
        string? notes = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");
        if (initialStatus is not (EnrollmentStatus.Active or EnrollmentStatus.PendingPayment))
            throw new DomainException("New enrollment must start as Active or PendingPayment.");

        var now = DateTime.UtcNow;
        var enrollment = new ClassEnrollment
        {
            ClassId = classId,
            StudentUserId = studentUserId,
            Status = initialStatus,
            EnrolledAt = now,
            ActivatedAt = initialStatus == EnrollmentStatus.Active ? now : null,
            Notes = NormalizeOptional(notes)
        };
        enrollment.MarkCreated(currentUserId);
        enrollment.StatusChanges.Add(EnrollmentStatusChange.Create(
            enrollment, null, initialStatus, currentUserId, "Enrollment created"));
        return enrollment;
    }

    public void Activate(int? currentUserId = null, string? note = null)
    {
        Transition(EnrollmentStatus.Active, currentUserId, note ?? "Activated by staff");
        ActivatedAt ??= DateTime.UtcNow;
        DroppedAt = null;
    }

    public void Drop(int? currentUserId = null, string? note = null)
    {
        Transition(EnrollmentStatus.Dropped, currentUserId, note ?? "Dropped");
        DroppedAt = DateTime.UtcNow;
    }

    public void Suspend(int? currentUserId = null, string? note = null)
        => Transition(EnrollmentStatus.Suspended, currentUserId, note ?? "Suspended");

    public void Resume(int? currentUserId = null, string? note = null)
    {
        Transition(EnrollmentStatus.Active, currentUserId, note ?? "Resumed from suspension");
        ActivatedAt ??= DateTime.UtcNow;
    }

    public void Complete(int? currentUserId = null, string? note = null)
        => Transition(EnrollmentStatus.Completed, currentUserId, note ?? "Completed");

    public void MarkTransferredOut(int? currentUserId = null, string? note = null)
        => Transition(EnrollmentStatus.TransferredOut, currentUserId, note ?? "Transferred out");

    private void Transition(EnrollmentStatus to, int? currentUserId, string note)
    {
        if (!IsAllowed(Status, to))
            throw new DomainException($"Cannot transition enrollment from {Status} to {to}.");

        var from = Status;
        Status = to;
        if (!string.IsNullOrWhiteSpace(note))
            Notes = note.Trim();
        MarkUpdated(currentUserId);
        StatusChanges.Add(EnrollmentStatusChange.Create(this, from, to, currentUserId, note));
    }

    /// <summary>DOMAIN §7.1 allowed edges. Completed → Active forbidden without Director policy (out of scope).</summary>
    private static bool IsAllowed(EnrollmentStatus from, EnrollmentStatus to) => (from, to) switch
    {
        (EnrollmentStatus.PendingPayment, EnrollmentStatus.Active) => true,
        (EnrollmentStatus.PendingPayment, EnrollmentStatus.Dropped) => true,
        (EnrollmentStatus.Active, EnrollmentStatus.Suspended) => true,
        (EnrollmentStatus.Active, EnrollmentStatus.Dropped) => true,
        (EnrollmentStatus.Active, EnrollmentStatus.Completed) => true,
        (EnrollmentStatus.Active, EnrollmentStatus.TransferredOut) => true,
        (EnrollmentStatus.Suspended, EnrollmentStatus.Active) => true,
        (EnrollmentStatus.Suspended, EnrollmentStatus.Dropped) => true,
        _ => false
    };

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
