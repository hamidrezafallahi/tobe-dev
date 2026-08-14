using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN AttendanceRecord — one mark per (Occurrence, Student). INV-50.</summary>
public class AttendanceRecord : BaseEntity
{
    private AttendanceRecord() { }

    public int OccurrenceId { get; private set; }
    public ClassSessionOccurrence Occurrence { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public AttendanceStatus Status { get; private set; }
    public AttendanceSource Source { get; private set; } = AttendanceSource.Manual;
    public int? MarkedByUserId { get; private set; }
    public DateTime MarkedAt { get; private set; }
    public string? Note { get; private set; }

    public static AttendanceRecord MarkManual(
        int occurrenceId,
        int studentUserId,
        AttendanceStatus status,
        int? markedByUserId,
        string? note = null)
    {
        if (occurrenceId <= 0)
            throw new DomainException("Occurrence is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");
        if (!Enum.IsDefined(status))
            throw new DomainException("Invalid attendance status.");

        var record = new AttendanceRecord
        {
            OccurrenceId = occurrenceId,
            StudentUserId = studentUserId,
            Status = status,
            Source = AttendanceSource.Manual,
            MarkedByUserId = markedByUserId,
            MarkedAt = DateTime.UtcNow,
            Note = NormalizeOptional(note)
        };
        record.MarkCreated(markedByUserId);
        return record;
    }

    public void UpdateManual(AttendanceStatus status, int? markedByUserId, string? note = null)
    {
        if (!Enum.IsDefined(status))
            throw new DomainException("Invalid attendance status.");

        Status = status;
        Source = AttendanceSource.Manual;
        MarkedByUserId = markedByUserId;
        MarkedAt = DateTime.UtcNow;
        if (note is not null)
            Note = NormalizeOptional(note);
        MarkUpdated(markedByUserId);
    }

    /// <summary>Teacher-confirmed suggestion from LiveSession (P024). Does not replace Manual via domain alone — callers skip Manual.</summary>
    public static AttendanceRecord MarkLiveSessionAuto(
        int occurrenceId,
        int studentUserId,
        AttendanceStatus status,
        int? markedByUserId,
        string? note = null)
    {
        if (occurrenceId <= 0)
            throw new DomainException("Occurrence is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");
        if (status is not (AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Absent))
            throw new DomainException("Live auto-assist only suggests Present, Late, or Absent.");

        var record = new AttendanceRecord
        {
            OccurrenceId = occurrenceId,
            StudentUserId = studentUserId,
            Status = status,
            Source = AttendanceSource.LiveSessionAuto,
            MarkedByUserId = markedByUserId,
            MarkedAt = DateTime.UtcNow,
            Note = NormalizeOptional(note)
        };
        record.MarkCreated(markedByUserId);
        return record;
    }

    public void UpdateLiveSessionAuto(AttendanceStatus status, int? markedByUserId, string? note = null)
    {
        if (Source == AttendanceSource.Manual)
            throw new DomainException("Cannot overwrite a Manual attendance mark with LiveSessionAuto.");
        if (status is not (AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Absent))
            throw new DomainException("Live auto-assist only suggests Present, Late, or Absent.");

        Status = status;
        Source = AttendanceSource.LiveSessionAuto;
        MarkedByUserId = markedByUserId;
        MarkedAt = DateTime.UtcNow;
        if (note is not null)
            Note = NormalizeOptional(note);
        MarkUpdated(markedByUserId);
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
