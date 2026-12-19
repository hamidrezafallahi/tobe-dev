using Common;
using FluentValidation;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Attendance;

public class MarkAttendanceCommandValidator : AbstractValidator<MarkAttendanceCommand>
{
    public MarkAttendanceCommandValidator()
    {
        RuleFor(x => x.OccurrenceId).GreaterThan(0);
        RuleFor(x => x.StudentUserId).GreaterThan(0);
        RuleFor(x => x.Status).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class MarkAttendanceCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<MarkAttendanceCommand, ServiceResult<AttendanceRecordDto>>
{
    public async Task<ServiceResult<AttendanceRecordDto>> Handle(
        MarkAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<AttendanceStatus>(request.Status, true, out var status)
            || !Enum.IsDefined(status))
            return ServiceResult<AttendanceRecordDto>.Failed("Status must be Present, Late, Absent, or Excused.");

        var occurrence = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .FirstOrDefaultAsync(o => o.Id == request.OccurrenceId, cancellationToken);
        if (occurrence is null)
            return ServiceResult<AttendanceRecordDto>.NotFound("Occurrence not found.");

        if (occurrence.Status == OccurrenceStatus.Cancelled)
            return ServiceResult<AttendanceRecordDto>.Conflict("Cannot mark attendance on a cancelled occurrence.");

        var auth = await AttendanceAuth.EnsureCanManageAsync(
            db, occurrence.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<AttendanceRecordDto>.Forbidden(auth);

        var enrollment = await db.ClassEnrollments
            .Include(e => e.Student)
            .FirstOrDefaultAsync(
                e => e.ClassId == occurrence.ClassId && e.StudentUserId == request.StudentUserId,
                cancellationToken);
        if (enrollment is null)
            return ServiceResult<AttendanceRecordDto>.Failed("Student is not enrolled in this class.");
        if (enrollment.Status != EnrollmentStatus.Active)
            return ServiceResult<AttendanceRecordDto>.Conflict(
                "Attendance can only be marked for Active enrollments.");

        var existing = await db.AttendanceRecords
            .FirstOrDefaultAsync(
                a => a.OccurrenceId == request.OccurrenceId && a.StudentUserId == request.StudentUserId,
                cancellationToken);

        var alreadyAbsent = existing?.Status == AttendanceStatus.Absent;
        AttendanceRecord record;
        try
        {
            if (existing is null)
            {
                record = AttendanceRecord.MarkManual(
                    request.OccurrenceId,
                    request.StudentUserId,
                    status,
                    request.CurrentUserId,
                    request.Note);
                db.AttendanceRecords.Add(record);
            }
            else
            {
                existing.UpdateManual(status, request.CurrentUserId, request.Note);
                record = existing;
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AttendanceRecordDto>.Failed(ex.Message);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return ServiceResult<AttendanceRecordDto>.Conflict(
                "Attendance already exists for this occurrence and student.");
        }

        if (record.Status == AttendanceStatus.Absent && !alreadyAbsent)
            await notifier.MarkedAbsentAsync(record.Id, record.StudentUserId, occurrence);

        return ServiceResult<AttendanceRecordDto>.Ok(new AttendanceRecordDto(
            record.Id,
            record.OccurrenceId,
            occurrence.ClassId,
            record.StudentUserId,
            (enrollment.Student.FirstName + " " + enrollment.Student.LastName),
            enrollment.Student.Email ?? "",
            record.Status.ToString(),
            record.Source.ToString(),
            record.MarkedByUserId,
            record.MarkedAt,
            record.Note));
    }
}

public class ConfirmLiveAttendanceSuggestionsCommandValidator
    : AbstractValidator<ConfirmLiveAttendanceSuggestionsCommand>
{
    public ConfirmLiveAttendanceSuggestionsCommandValidator()
    {
        RuleFor(x => x.OccurrenceId).GreaterThan(0);
    }
}

public class ConfirmLiveAttendanceSuggestionsCommandHandler(IUnitOfWork db)
    : IRequestHandler<ConfirmLiveAttendanceSuggestionsCommand, ServiceResult<ConfirmAttendanceSuggestionsResultDto>>
{
    public async Task<ServiceResult<ConfirmAttendanceSuggestionsResultDto>> Handle(
        ConfirmLiveAttendanceSuggestionsCommand request,
        CancellationToken cancellationToken)
    {
        var built = await LiveAttendanceAssist.BuildAsync(db, request.OccurrenceId, request.CurrentUserId, cancellationToken);
        if (built.Error is not null)
            return ServiceResult<ConfirmAttendanceSuggestionsResultDto>.Failed(
                built.Error.Error ?? "Failed to build suggestions.",
                built.Error.StatusCode);

        var suggestions = built.Suggestions!;
        var filter = request.StudentUserIds is { Count: > 0 }
            ? request.StudentUserIds.ToHashSet()
            : null;

        var existing = await db.AttendanceRecords
            .Where(a => a.OccurrenceId == request.OccurrenceId)
            .ToListAsync(cancellationToken);
        var byStudent = existing.ToDictionary(a => a.StudentUserId);

        var applied = new List<AttendanceRecordDto>();
        var skippedManual = 0;
        var skippedOther = 0;

        foreach (var row in suggestions.Rows)
        {
            if (filter is not null && !filter.Contains(row.StudentUserId))
                continue;

            if (!row.WillApply)
            {
                if (string.Equals(row.ExistingSource, nameof(AttendanceSource.Manual), StringComparison.OrdinalIgnoreCase))
                    skippedManual++;
                else
                    skippedOther++;
                continue;
            }

            if (!Enum.TryParse<AttendanceStatus>(row.SuggestedStatus, true, out var status))
            {
                skippedOther++;
                continue;
            }

            var note = $"Live auto-assist confirmed ({row.PresentSeconds}s / threshold {row.ThresholdSeconds}s)";
            AttendanceRecord record;
            try
            {
                if (byStudent.TryGetValue(row.StudentUserId, out var current))
                {
                    current.UpdateLiveSessionAuto(status, request.CurrentUserId, note);
                    record = current;
                }
                else
                {
                    record = AttendanceRecord.MarkLiveSessionAuto(
                        request.OccurrenceId,
                        row.StudentUserId,
                        status,
                        request.CurrentUserId,
                        note);
                    db.AttendanceRecords.Add(record);
                    byStudent[row.StudentUserId] = record;
                }
            }
            catch (DomainException ex)
            {
                return ServiceResult<ConfirmAttendanceSuggestionsResultDto>.Conflict(ex.Message);
            }

            applied.Add(new AttendanceRecordDto(
                record.Id,
                record.OccurrenceId,
                suggestions.ClassId,
                record.StudentUserId,
                row.StudentName,
                row.StudentEmail,
                record.Status.ToString(),
                record.Source.ToString(),
                record.MarkedByUserId,
                record.MarkedAt,
                record.Note));
        }

        if (applied.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        // Refresh IDs after insert
        foreach (var i in Enumerable.Range(0, applied.Count))
        {
            var dto = applied[i];
            if (dto.Id == 0 && byStudent.TryGetValue(dto.StudentUserId, out var entity))
            {
                applied[i] = dto with { Id = entity.Id, MarkedAt = entity.MarkedAt };
            }
        }

        return ServiceResult<ConfirmAttendanceSuggestionsResultDto>.Ok(
            new ConfirmAttendanceSuggestionsResultDto(
                request.OccurrenceId,
                applied.Count,
                skippedManual,
                skippedOther,
                applied));
    }
}


