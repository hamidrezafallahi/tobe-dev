using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Attendance;

public record GetOccurrenceAttendanceQuery(int OccurrenceId, int CurrentUserId)
    : IRequest<ServiceResult<OccurrenceAttendanceRosterDto>>;

public class GetOccurrenceAttendanceQueryHandler(IAppDbContext db)
    : IRequestHandler<GetOccurrenceAttendanceQuery, ServiceResult<OccurrenceAttendanceRosterDto>>
{
    public async Task<ServiceResult<OccurrenceAttendanceRosterDto>> Handle(
        GetOccurrenceAttendanceQuery request,
        CancellationToken cancellationToken)
    {
        var occurrence = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .FirstOrDefaultAsync(o => o.Id == request.OccurrenceId, cancellationToken);
        if (occurrence is null)
            return ServiceResult<OccurrenceAttendanceRosterDto>.NotFound("Occurrence not found.");

        var auth = await AttendanceAuth.EnsureCanManageAsync(
            db, occurrence.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<OccurrenceAttendanceRosterDto>.Forbidden(auth);

        var activeEnrollments = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == occurrence.ClassId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .ToListAsync(cancellationToken);

        var marks = await db.AttendanceRecords
            .Where(a => a.OccurrenceId == request.OccurrenceId)
            .ToListAsync(cancellationToken);
        var byStudent = marks.ToDictionary(a => a.StudentUserId);

        var rows = activeEnrollments.Select(e =>
        {
            byStudent.TryGetValue(e.StudentUserId, out var mark);
            return new AttendanceRosterRowDto(
                e.StudentUserId,
                e.Student.FullName,
                e.Student.Email,
                mark?.Id,
                mark?.Status.ToString(),
                mark?.Source.ToString(),
                mark?.MarkedByUserId,
                mark?.MarkedAt,
                mark?.Note);
        }).ToList();

        return ServiceResult<OccurrenceAttendanceRosterDto>.Ok(new OccurrenceAttendanceRosterDto(
            occurrence.Id,
            occurrence.ClassId,
            occurrence.Class.Title,
            occurrence.StartsAtUtc,
            occurrence.EndsAtUtc,
            rows));
    }
}

public record MarkAttendanceCommand(
    int OccurrenceId,
    int StudentUserId,
    string Status,
    string? Note,
    int CurrentUserId) : IRequest<ServiceResult<AttendanceRecordDto>>;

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

public class MarkAttendanceCommandHandler(IAppDbContext db)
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
        catch (DbUpdateException)
        {
            return ServiceResult<AttendanceRecordDto>.Conflict(
                "Attendance already exists for this occurrence and student (INV-50).");
        }

        return ServiceResult<AttendanceRecordDto>.Ok(new AttendanceRecordDto(
            record.Id,
            record.OccurrenceId,
            occurrence.ClassId,
            record.StudentUserId,
            enrollment.Student.FullName,
            enrollment.Student.Email,
            record.Status.ToString(),
            record.Source.ToString(),
            record.MarkedByUserId,
            record.MarkedAt,
            record.Note));
    }
}

public record GetLiveAttendanceSuggestionsQuery(int OccurrenceId, int CurrentUserId)
    : IRequest<ServiceResult<AttendanceSuggestionsDto>>;

public class GetLiveAttendanceSuggestionsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetLiveAttendanceSuggestionsQuery, ServiceResult<AttendanceSuggestionsDto>>
{
    public async Task<ServiceResult<AttendanceSuggestionsDto>> Handle(
        GetLiveAttendanceSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        var built = await LiveAttendanceAssist.BuildAsync(db, request.OccurrenceId, request.CurrentUserId, cancellationToken);
        if (built.Error is not null)
            return built.Error;
        return ServiceResult<AttendanceSuggestionsDto>.Ok(built.Suggestions!);
    }
}

public record ConfirmLiveAttendanceSuggestionsCommand(
    int OccurrenceId,
    IReadOnlyList<int>? StudentUserIds,
    int CurrentUserId) : IRequest<ServiceResult<ConfirmAttendanceSuggestionsResultDto>>;

public class ConfirmLiveAttendanceSuggestionsCommandValidator
    : AbstractValidator<ConfirmLiveAttendanceSuggestionsCommand>
{
    public ConfirmLiveAttendanceSuggestionsCommandValidator()
    {
        RuleFor(x => x.OccurrenceId).GreaterThan(0);
    }
}

public class ConfirmLiveAttendanceSuggestionsCommandHandler(IAppDbContext db)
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

internal static class LiveAttendanceAssist
{
    public sealed record BuildResult(
        AttendanceSuggestionsDto? Suggestions,
        ServiceResult<AttendanceSuggestionsDto>? Error);

    public static async Task<BuildResult> BuildAsync(
        IAppDbContext db,
        int occurrenceId,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var occurrence = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .FirstOrDefaultAsync(o => o.Id == occurrenceId, cancellationToken);
        if (occurrence is null)
            return new BuildResult(null, ServiceResult<AttendanceSuggestionsDto>.NotFound("Occurrence not found."));

        var auth = await AttendanceAuth.EnsureCanManageAsync(
            db, occurrence.Class, currentUserId, cancellationToken);
        if (auth is not null)
            return new BuildResult(null, ServiceResult<AttendanceSuggestionsDto>.Forbidden(auth));

        var live = await ResolveLiveSessionAsync(db, occurrence, cancellationToken);
        if (live is null)
            return new BuildResult(null, ServiceResult<AttendanceSuggestionsDto>.Failed(
                "No LiveSession linked or overlapping this occurrence."));

        var sessionEnd = live.EndedAt ?? DateTime.UtcNow;
        var duration = Math.Max(1, (int)Math.Floor((sessionEnd - live.StartedAt).TotalSeconds));
        var threshold = LiveAttendancePolicy.PresentThresholdSeconds(duration);

        var participants = await db.LiveSessionParticipants
            .Where(p => p.LiveSessionId == live.Id)
            .ToListAsync(cancellationToken);
        // Prefer longest stint if multiple rows (rejoin creates one row with updated JoinedAt)
        var byUser = participants
            .GroupBy(p => p.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(p => LiveAttendancePolicy.PresentSeconds(p.JoinedAt, p.LeftAt, sessionEnd))
                    .First());

        var activeEnrollments = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == occurrence.ClassId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .ToListAsync(cancellationToken);

        var marks = await db.AttendanceRecords
            .Where(a => a.OccurrenceId == occurrenceId)
            .ToListAsync(cancellationToken);
        var markByStudent = marks.ToDictionary(a => a.StudentUserId);

        var rows = activeEnrollments.Select(e =>
        {
            var everJoined = byUser.TryGetValue(e.StudentUserId, out var part);
            var presentSeconds = everJoined
                ? LiveAttendancePolicy.PresentSeconds(part!.JoinedAt, part.LeftAt, sessionEnd)
                : 0;
            var suggested = LiveAttendancePolicy.Suggest(presentSeconds, duration, everJoined);

            markByStudent.TryGetValue(e.StudentUserId, out var existing);
            var isManual = existing?.Source == AttendanceSource.Manual;
            var willApply = !isManual;
            string? skipReason = isManual
                ? "Existing Manual mark is preserved; confirm will not overwrite."
                : null;

            return new AttendanceSuggestionRowDto(
                e.StudentUserId,
                e.Student.FullName,
                e.Student.Email,
                suggested.ToString(),
                presentSeconds,
                threshold,
                everJoined,
                willApply,
                skipReason,
                existing?.Status.ToString(),
                existing?.Source.ToString());
        }).ToList();

        return new BuildResult(
            new AttendanceSuggestionsDto(
                occurrence.Id,
                occurrence.ClassId,
                live.Id,
                live.StartedAt,
                live.EndedAt,
                duration,
                rows),
            null);
    }

    private static async Task<LiveSession?> ResolveLiveSessionAsync(
        IAppDbContext db,
        ClassSessionOccurrence occurrence,
        CancellationToken cancellationToken)
    {
        if (occurrence.LiveSessionId is int linkedId)
        {
            return await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == linkedId, cancellationToken);
        }

        // Fallback: live session opened on the same UTC day as the occurrence.
        var day = DateOnly.FromDateTime(occurrence.StartsAtUtc);
        var dayStart = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        return await db.LiveSessions
            .Where(s => s.ClassId == occurrence.ClassId
                        && s.StartedAt >= dayStart
                        && s.StartedAt < dayEnd)
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

public record GetClassAttendanceReportQuery(
    int ClassId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int CurrentUserId) : IRequest<ServiceResult<ClassAttendanceReportDto>>;

public class GetClassAttendanceReportQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassAttendanceReportQuery, ServiceResult<ClassAttendanceReportDto>>
{
    public async Task<ServiceResult<ClassAttendanceReportDto>> Handle(
        GetClassAttendanceReportQuery request,
        CancellationToken cancellationToken)
    {
        var built = await ClassAttendanceReportBuilder.BuildAsync(
            db, request.ClassId, request.FromUtc, request.ToUtc, request.CurrentUserId, cancellationToken);
        if (built.Error is not null)
            return built.Error;
        return ServiceResult<ClassAttendanceReportDto>.Ok(built.Report!);
    }
}

public static class ClassAttendanceReportBuilder
{
    public sealed record BuildResult(
        ClassAttendanceReportDto? Report,
        ServiceResult<ClassAttendanceReportDto>? Error);

    public static async Task<BuildResult> BuildAsync(
        IAppDbContext db,
        int classId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);
        if (courseClass is null)
            return new BuildResult(null, ServiceResult<ClassAttendanceReportDto>.NotFound("Class not found."));

        var auth = await AttendanceAuth.EnsureStaffReportAsync(db, currentUserId, cancellationToken);
        if (auth is not null)
            return new BuildResult(null, ServiceResult<ClassAttendanceReportDto>.Forbidden(auth));

        var occQuery = db.ClassSessionOccurrences
            .Where(o => o.ClassId == classId && o.Status != OccurrenceStatus.Cancelled);
        if (fromUtc is DateTime from)
            occQuery = occQuery.Where(o => o.StartsAtUtc >= from);
        if (toUtc is DateTime to)
            occQuery = occQuery.Where(o => o.StartsAtUtc < to);

        var occurrences = await occQuery
            .OrderBy(o => o.StartsAtUtc)
            .ToListAsync(cancellationToken);

        var students = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == classId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .Select(e => new { e.StudentUserId, e.Student.FullName, e.Student.Email })
            .ToListAsync(cancellationToken);

        var occurrenceIds = occurrences.Select(o => o.Id).ToList();
        var marks = occurrenceIds.Count == 0
            ? []
            : await db.AttendanceRecords
                .Where(a => occurrenceIds.Contains(a.OccurrenceId))
                .ToListAsync(cancellationToken);
        var markLookup = marks.ToDictionary(a => (a.OccurrenceId, a.StudentUserId));

        var rows = new List<ClassAttendanceReportRowDto>();
        foreach (var occ in occurrences)
        {
            foreach (var student in students)
            {
                markLookup.TryGetValue((occ.Id, student.StudentUserId), out var mark);
                rows.Add(new ClassAttendanceReportRowDto(
                    occ.Id,
                    occ.StartsAtUtc,
                    occ.EndsAtUtc,
                    occ.SequenceNo,
                    student.StudentUserId,
                    student.FullName,
                    student.Email,
                    mark?.Status.ToString(),
                    mark?.Source.ToString(),
                    mark?.MarkedAt,
                    mark?.Note));
            }
        }

        return new BuildResult(
            new ClassAttendanceReportDto(
                courseClass.Id,
                courseClass.Title,
                fromUtc,
                toUtc,
                occurrences.Count,
                students.Count,
                rows),
            null);
    }

    public static string ToCsv(ClassAttendanceReportDto report)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(
            "ClassId,ClassTitle,OccurrenceId,StartsAtUtc,EndsAtUtc,SequenceNo,StudentUserId,StudentName,StudentEmail,Status,Source,MarkedAt,Note");
        foreach (var row in report.Rows)
        {
            sb.Append(Csv(report.ClassId.ToString()));
            sb.Append(',');
            sb.Append(Csv(report.ClassTitle));
            sb.Append(',');
            sb.Append(Csv(row.OccurrenceId.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.StartsAtUtc.ToUniversalTime().ToString("o")));
            sb.Append(',');
            sb.Append(Csv(row.EndsAtUtc.ToUniversalTime().ToString("o")));
            sb.Append(',');
            sb.Append(Csv(row.SequenceNo.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.StudentUserId.ToString()));
            sb.Append(',');
            sb.Append(Csv(row.StudentName));
            sb.Append(',');
            sb.Append(Csv(row.StudentEmail));
            sb.Append(',');
            sb.Append(Csv(row.Status ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.Source ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.MarkedAt?.ToUniversalTime().ToString("o") ?? ""));
            sb.Append(',');
            sb.Append(Csv(row.Note ?? ""));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Csv(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}

internal static class AttendanceAuth
{
    public static async Task<string?> EnsureCanManageAsync(
        IAppDbContext db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return "User not found.";

        var role = user.Role.Name;
        if (RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            return null;

        if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase)
            && courseClass.TeacherUserId == currentUserId)
            return null;

        return "Only the class teacher or staff can manage attendance.";
    }

    /// <summary>P025 — class attendance report / CSV is Staff (Director/Staff/Developer).</summary>
    public static async Task<string?> EnsureStaffReportAsync(
        IAppDbContext db,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return "User not found.";

        if (RoleNames.AdminRoles.Contains(user.Role.Name, StringComparer.OrdinalIgnoreCase))
            return null;

        return "Only Staff can view or download class attendance reports.";
    }
}
