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

internal static class LiveAttendanceAssist
{
    public sealed record BuildResult(
        AttendanceSuggestionsDto? Suggestions,
        ServiceResult<AttendanceSuggestionsDto>? Error);

    public static async Task<BuildResult> BuildAsync(
        IUnitOfWork db,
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
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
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
                (e.Student.FirstName + " " + e.Student.LastName),
                e.Student.Email ?? "",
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
        IUnitOfWork db,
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

public static class ClassAttendanceReportBuilder
{
    public sealed record BuildResult(
        ClassAttendanceReportDto? Report,
        ServiceResult<ClassAttendanceReportDto>? Error);

    public static async Task<BuildResult> BuildAsync(
        IUnitOfWork db,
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
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
            .Select(e => new { e.StudentUserId, FullName = (e.Student.FirstName + " " + e.Student.LastName), e.Student.Email })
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
                    student.Email ?? "",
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
        IUnitOfWork db,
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
        IUnitOfWork db,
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


