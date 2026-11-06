using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN ClassSessionOccurrence — materialized session instance (UTC).</summary>
public class ClassSessionOccurrence : BaseEntity
{
    private ClassSessionOccurrence() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public int SequenceNo { get; private set; }
    public int? SourceScheduleId { get; private set; }
    public ClassSchedule? SourceSchedule { get; private set; }
    public OccurrenceStatus Status { get; private set; } = OccurrenceStatus.Scheduled;
    public int? LiveSessionId { get; private set; }
    public string? TitleOverride { get; private set; }
    public bool IsMakeup { get; private set; }

    public ICollection<AttendanceRecord> AttendanceRecords { get; private set; } = new List<AttendanceRecord>();

    public static ClassSessionOccurrence Create(
        int classId,
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        int sequenceNo,
        int? sourceScheduleId = null,
        string? titleOverride = null,
        bool isMakeup = false,
        int? currentUserId = null)
    {
        Validate(classId, startsAtUtc, endsAtUtc, sequenceNo);
        var occurrence = new ClassSessionOccurrence
        {
            ClassId = classId,
            StartsAtUtc = EnsureUtc(startsAtUtc),
            EndsAtUtc = EnsureUtc(endsAtUtc),
            SequenceNo = sequenceNo,
            SourceScheduleId = sourceScheduleId,
            Status = OccurrenceStatus.Scheduled,
            TitleOverride = NormalizeOptional(titleOverride),
            IsMakeup = isMakeup
        };
        occurrence.MarkCreated(currentUserId);
        return occurrence;
    }

    public void Cancel(int? currentUserId = null)
    {
        if (Status is OccurrenceStatus.Completed or OccurrenceStatus.Cancelled)
            throw new DomainException("This session cannot be cancelled in its current status.");
        Status = OccurrenceStatus.Cancelled;
        MarkUpdated(currentUserId);
    }

    public void AttachLiveSession(int liveSessionId, int? currentUserId = null)
    {
        if (liveSessionId <= 0)
            throw new DomainException("Live session is required.");
        if (Status == OccurrenceStatus.Cancelled)
            throw new DomainException("Cannot attach live session to a cancelled occurrence.");
        LiveSessionId = liveSessionId;
        if (Status == OccurrenceStatus.Scheduled)
            Status = OccurrenceStatus.Live;
        MarkUpdated(currentUserId);
    }

    private static void Validate(int classId, DateTime startsAtUtc, DateTime endsAtUtc, int sequenceNo)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (endsAtUtc <= startsAtUtc)
            throw new DomainException("Occurrence end must be after start.");
        if (sequenceNo < 1)
            throw new DomainException("Sequence number must be at least 1.");
    }

    private static DateTime EnsureUtc(DateTime value)
        => value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
