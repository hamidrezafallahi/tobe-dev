using Common;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Gradebook;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Certificates;

internal static class CertificateIssuePersistence
{
    public static async Task<ServiceResult<CertificateDto>> PersistIssuedAsync(
        IUnitOfWork db,
        IAuditLogWriter auditLog,
        Certificate cert,
        int actorUserId,
        CancellationToken cancellationToken)
    {
        db.Certificates.Add(cert);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return ServiceResult<CertificateDto>.Conflict("Could not allocate a unique serial; retry.");
        }

        await auditLog.WriteAsync(
            AuditActions.CertificateIssue,
            AuditEntityTypes.Certificate,
            cert.Id,
            actorUserId,
            before: null,
            after: new
            {
                cert.EnrollmentId,
                Type = cert.Type.ToString(),
                cert.SerialNumber,
                cert.AttendancePercent,
                cert.RequiredAttendancePercent,
                cert.FinalPercent,
                cert.RequiredFinalPercent
            },
            cancellationToken);

        return ServiceResult<CertificateDto>.Ok(CertificateMaps.ToDto(cert));
    }
}

internal static class CertificateSerial
{
    public static async Task<string> AllocateAsync(
        IUnitOfWork db,
        string prefix,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var serial = $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8]}".ToUpperInvariant();
            var taken = await db.Certificates.AnyAsync(c => c.SerialNumber == serial, cancellationToken);
            if (!taken)
                return serial;
        }

        throw new DomainException("Could not allocate a unique certificate serial.");
    }
}

internal static class AttendanceCertificateEligibility
{
    public sealed record Stats(int AttendancePercent, int PresentOrExcusedCount, int OccurrenceCount);

    public static async Task<Stats> ComputeAsync(
        IUnitOfWork db,
        int classId,
        int studentUserId,
        CancellationToken cancellationToken)
    {
        var occurrenceIds = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == classId && o.Status != OccurrenceStatus.Cancelled)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        if (occurrenceIds.Count == 0)
            return new Stats(0, 0, 0);

        var presentOrExcused = await db.AttendanceRecords.CountAsync(
            a => occurrenceIds.Contains(a.OccurrenceId)
                && a.StudentUserId == studentUserId
                && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Excused),
            cancellationToken);

        return new Stats(
            GradebookPolicy.ItemPercent(presentOrExcused, occurrenceIds.Count),
            presentOrExcused,
            occurrenceIds.Count);
    }
}

internal static class StudentFinalGrade
{
    public sealed record Snapshot(
        int FinalPercent,
        int? AttendancePercent,
        int? HomeworkPercent,
        int? QuizPercent);

    public static async Task<Snapshot> ComputeAsync(
        IUnitOfWork db,
        CourseClass courseClass,
        int studentUserId,
        CancellationToken cancellationToken)
    {
        var occurrenceIds = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == courseClass.Id && o.Status != OccurrenceStatus.Cancelled)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        var presentOrExcused = occurrenceIds.Count == 0
            ? 0
            : await db.AttendanceRecords.CountAsync(
                a => occurrenceIds.Contains(a.OccurrenceId)
                    && a.StudentUserId == studentUserId
                    && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Excused),
                cancellationToken);

        int? attendancePct = occurrenceIds.Count == 0
            ? null
            : GradebookPolicy.ItemPercent(presentOrExcused, occurrenceIds.Count);

        var assignments = await db.ClassAssignments
            .Where(a => a.ClassId == courseClass.Id)
            .Select(a => new { a.Id, a.MaxScore })
            .ToListAsync(cancellationToken);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : await db.AssignmentSubmissions
                .Where(s => assignmentIds.Contains(s.AssignmentId)
                    && s.StudentUserId == studentUserId
                    && s.Score != null)
                .Select(s => new { s.AssignmentId, Score = s.Score!.Value })
                .ToListAsync(cancellationToken);

        var hwPercents = new List<int>(assignments.Count);
        foreach (var assignment in assignments)
        {
            var sub = submissions.FirstOrDefault(s => s.AssignmentId == assignment.Id);
            hwPercents.Add(sub is null
                ? 0
                : GradebookPolicy.ItemPercent(sub.Score, assignment.MaxScore));
        }
        var homeworkPct = GradebookPolicy.AveragePercent(hwPercents);

        var quizzes = await db.ClassQuizzes
            .Where(q => q.ClassId == courseClass.Id && q.IsPublished)
            .Select(q => new { q.Id, q.MaxScore })
            .ToListAsync(cancellationToken);
        var quizIds = quizzes.Select(q => q.Id).ToList();
        var attempts = quizIds.Count == 0
            ? []
            : await db.QuizAttempts
                .Where(a => quizIds.Contains(a.QuizId)
                    && a.StudentUserId == studentUserId
                    && a.CompletedAt != null
                    && a.Score != null)
                .Select(a => new { a.QuizId, Score = a.Score!.Value, a.MaxScore })
                .ToListAsync(cancellationToken);

        var quizPercents = new List<int>(quizzes.Count);
        foreach (var quiz in quizzes)
        {
            var attempt = attempts.FirstOrDefault(a => a.QuizId == quiz.Id);
            if (attempt is null)
            {
                quizPercents.Add(0);
                continue;
            }
            var max = attempt.MaxScore is > 0 ? attempt.MaxScore.Value : quiz.MaxScore;
            quizPercents.Add(GradebookPolicy.ItemPercent(attempt.Score, max));
        }
        var quizPct = GradebookPolicy.AveragePercent(quizPercents);

        var resolved = await GradebookWeightResolver.ResolveAsync(db, courseClass, cancellationToken);
        var final = GradebookPolicy.Combine(
            attendancePct,
            homeworkPct,
            quizPct,
            resolved.AttendancePercent,
            resolved.HomeworkPercent,
            resolved.QuizzesPercent);

        return new Snapshot(final, attendancePct, homeworkPct, quizPct);
    }
}

internal static class CertificateMaps
{
    public static CertificateDto ToDto(Certificate cert) => new(
        cert.Id,
        cert.EnrollmentId,
        cert.Type.ToString(),
        cert.IssuedAt,
        cert.SerialNumber,
        cert.PayloadHash,
        cert.PdfPath,
        cert.AttendancePercent,
        cert.RequiredAttendancePercent,
        cert.PresentOrExcusedCount,
        cert.OccurrenceCount,
        cert.FinalPercent,
        cert.RequiredFinalPercent,
        cert.StudentName,
        cert.ClassTitle,
        cert.IssuedByUserId);

    public static ServiceResult<CertificatePdfFileDto> TryToPdf(Certificate cert, ICertificatePdfGenerator pdf)
    {
        if (cert.Type == CertificateType.Attendance)
        {
            var bytes = pdf.GenerateAttendance(new AttendanceCertificatePdfModel(
                cert.SerialNumber,
                cert.StudentName,
                cert.ClassTitle,
                cert.AttendancePercent,
                cert.RequiredAttendancePercent,
                cert.PresentOrExcusedCount,
                cert.OccurrenceCount,
                cert.IssuedAt,
                cert.PayloadHash));
            return ServiceResult<CertificatePdfFileDto>.Ok(
                new CertificatePdfFileDto(bytes, $"certificate-{cert.SerialNumber}.pdf"));
        }

        if (cert.Type == CertificateType.Completion)
        {
            var bytes = pdf.GenerateCompletion(new CompletionCertificatePdfModel(
                cert.SerialNumber,
                cert.StudentName,
                cert.ClassTitle,
                cert.AttendancePercent,
                cert.RequiredAttendancePercent,
                cert.FinalPercent ?? 0,
                cert.RequiredFinalPercent ?? 0,
                cert.PresentOrExcusedCount,
                cert.OccurrenceCount,
                cert.IssuedAt,
                cert.PayloadHash));
            return ServiceResult<CertificatePdfFileDto>.Ok(
                new CertificatePdfFileDto(bytes, $"certificate-{cert.SerialNumber}.pdf"));
        }

        return ServiceResult<CertificatePdfFileDto>.Failed("Certificate type is not supported yet.");
    }
}


