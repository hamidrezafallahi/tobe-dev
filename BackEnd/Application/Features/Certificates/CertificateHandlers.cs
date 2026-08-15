using Common;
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

public record IssueAttendanceCertificateCommand(int EnrollmentId, int CurrentUserId)
    : IRequest<ServiceResult<CertificateDto>>;

public class IssueAttendanceCertificateCommandHandler(
    IAppDbContext db,
    IOptions<CertificateOptions> options,
    IAuditLogWriter auditLog)
    : IRequestHandler<IssueAttendanceCertificateCommand, ServiceResult<CertificateDto>>
{
    public async Task<ServiceResult<CertificateDto>> Handle(
        IssueAttendanceCertificateCommand request,
        CancellationToken cancellationToken)
    {
        var enrollment = await db.ClassEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .FirstOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken);
        if (enrollment is null)
            return ServiceResult<CertificateDto>.NotFound("Enrollment not found.");

        var existing = await db.Certificates.AnyAsync(
            c => c.EnrollmentId == enrollment.Id && c.Type == CertificateType.Attendance,
            cancellationToken);
        if (existing)
            return ServiceResult<CertificateDto>.Conflict("Attendance certificate already issued for this enrollment.");

        var stats = await AttendanceCertificateEligibility.ComputeAsync(
            db, enrollment.ClassId, enrollment.StudentUserId, cancellationToken);
        var required = Math.Clamp(options.Value.MinAttendancePercent, 1, 100);

        Certificate cert;
        try
        {
            var serial = await CertificateSerial.AllocateAsync(db, "ATT", cancellationToken);
            cert = Certificate.IssueAttendance(
                enrollment,
                serial,
                stats.AttendancePercent,
                required,
                stats.PresentOrExcusedCount,
                stats.OccurrenceCount,
                enrollment.Student?.FullName ?? "",
                enrollment.Class?.Title ?? "",
                request.CurrentUserId,
                request.CurrentUserId);
            cert.SetPdfPath($"/api/Certificates/by-serial/{serial}/certificate.pdf", request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CertificateDto>.Failed(ex.Message);
        }

        return await CertificateIssuePersistence.PersistIssuedAsync(db, auditLog, cert, request.CurrentUserId, cancellationToken);
    }
}

public record IssueCompletionCertificateCommand(int EnrollmentId, int CurrentUserId)
    : IRequest<ServiceResult<CertificateDto>>;

public class IssueCompletionCertificateCommandHandler(
    IAppDbContext db,
    IOptions<CertificateOptions> options,
    IAuditLogWriter auditLog)
    : IRequestHandler<IssueCompletionCertificateCommand, ServiceResult<CertificateDto>>
{
    public async Task<ServiceResult<CertificateDto>> Handle(
        IssueCompletionCertificateCommand request,
        CancellationToken cancellationToken)
    {
        var enrollment = await db.ClassEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .FirstOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken);
        if (enrollment is null)
            return ServiceResult<CertificateDto>.NotFound("Enrollment not found.");

        var existing = await db.Certificates.AnyAsync(
            c => c.EnrollmentId == enrollment.Id && c.Type == CertificateType.Completion,
            cancellationToken);
        if (existing)
            return ServiceResult<CertificateDto>.Conflict("Completion certificate already issued for this enrollment.");

        var requiredAttendance = Math.Clamp(options.Value.MinAttendancePercent, 1, 100);
        var requiredFinal = Math.Clamp(options.Value.MinFinalPercent, 1, 100);
        var attendance = await AttendanceCertificateEligibility.ComputeAsync(
            db, enrollment.ClassId, enrollment.StudentUserId, cancellationToken);
        var grades = await StudentFinalGrade.ComputeAsync(
            db, enrollment.Class!, enrollment.StudentUserId, cancellationToken);

        Certificate cert;
        try
        {
            var serial = await CertificateSerial.AllocateAsync(db, "CMP", cancellationToken);
            cert = Certificate.IssueCompletion(
                enrollment,
                serial,
                attendance.AttendancePercent,
                requiredAttendance,
                attendance.PresentOrExcusedCount,
                attendance.OccurrenceCount,
                grades.FinalPercent,
                requiredFinal,
                enrollment.Student?.FullName ?? "",
                enrollment.Class?.Title ?? "",
                request.CurrentUserId,
                request.CurrentUserId);
            cert.SetPdfPath($"/api/Certificates/by-serial/{serial}/certificate.pdf", request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CertificateDto>.Failed(ex.Message);
        }

        return await CertificateIssuePersistence.PersistIssuedAsync(db, auditLog, cert, request.CurrentUserId, cancellationToken);
    }
}

public record GetCertificatesQuery(int? ClassId, int? EnrollmentId)
    : IRequest<ServiceResult<List<CertificateDto>>>;

public class GetCertificatesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetCertificatesQuery, ServiceResult<List<CertificateDto>>>
{
    public async Task<ServiceResult<List<CertificateDto>>> Handle(
        GetCertificatesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ClassId is null && request.EnrollmentId is null)
            return ServiceResult<List<CertificateDto>>.Failed("classId or enrollmentId is required.");

        var query = db.Certificates.AsNoTracking().AsQueryable();
        if (request.EnrollmentId is > 0)
            query = query.Where(c => c.EnrollmentId == request.EnrollmentId.Value);
        if (request.ClassId is > 0)
            query = query.Where(c => c.Enrollment.ClassId == request.ClassId.Value);

        var rows = await query
            .OrderByDescending(c => c.IssuedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<CertificateDto>>.Ok(rows.Select(CertificateMaps.ToDto).ToList());
    }
}

public record GetCertificateEligibilityQuery(int ClassId)
    : IRequest<ServiceResult<List<CertificateEligibilityDto>>>;

public class GetCertificateEligibilityQueryHandler(
    IAppDbContext db,
    IOptions<CertificateOptions> options)
    : IRequestHandler<GetCertificateEligibilityQuery, ServiceResult<List<CertificateEligibilityDto>>>
{
    public async Task<ServiceResult<List<CertificateEligibilityDto>>> Handle(
        GetCertificateEligibilityQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
            return ServiceResult<List<CertificateEligibilityDto>>.NotFound("Class not found.");

        var required = Math.Clamp(options.Value.MinAttendancePercent, 1, 100);
        var enrollments = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .OrderBy(e => e.Student.FullName)
            .ToListAsync(cancellationToken);

        var issued = await db.Certificates
            .Where(c => c.Type == CertificateType.Attendance && c.Enrollment.ClassId == request.ClassId)
            .Select(c => new { c.EnrollmentId, c.Id, c.SerialNumber })
            .ToListAsync(cancellationToken);
        var issuedLookup = issued.ToDictionary(x => x.EnrollmentId);

        var rows = new List<CertificateEligibilityDto>(enrollments.Count);
        foreach (var enrollment in enrollments)
        {
            var stats = await AttendanceCertificateEligibility.ComputeAsync(
                db, enrollment.ClassId, enrollment.StudentUserId, cancellationToken);
            issuedLookup.TryGetValue(enrollment.Id, out var cert);
            rows.Add(new CertificateEligibilityDto(
                enrollment.Id,
                enrollment.StudentUserId,
                enrollment.Student?.FullName ?? "",
                enrollment.Student?.Email ?? "",
                enrollment.Status.ToString(),
                stats.AttendancePercent,
                stats.PresentOrExcusedCount,
                stats.OccurrenceCount,
                required,
                stats.OccurrenceCount > 0 && stats.AttendancePercent >= required,
                cert?.Id,
                cert?.SerialNumber));
        }

        return ServiceResult<List<CertificateEligibilityDto>>.Ok(rows);
    }
}

public record GetCompletionEligibilityQuery(int ClassId)
    : IRequest<ServiceResult<List<CompletionEligibilityDto>>>;

public class GetCompletionEligibilityQueryHandler(
    IAppDbContext db,
    IOptions<CertificateOptions> options)
    : IRequestHandler<GetCompletionEligibilityQuery, ServiceResult<List<CompletionEligibilityDto>>>
{
    public async Task<ServiceResult<List<CompletionEligibilityDto>>> Handle(
        GetCompletionEligibilityQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<CompletionEligibilityDto>>.NotFound("Class not found.");

        var requiredAttendance = Math.Clamp(options.Value.MinAttendancePercent, 1, 100);
        var requiredFinal = Math.Clamp(options.Value.MinFinalPercent, 1, 100);

        var enrollments = await db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .OrderBy(e => e.Student.FullName)
            .ToListAsync(cancellationToken);

        var issued = await db.Certificates
            .Where(c => c.Type == CertificateType.Completion && c.Enrollment.ClassId == request.ClassId)
            .Select(c => new { c.EnrollmentId, c.Id, c.SerialNumber })
            .ToListAsync(cancellationToken);
        var issuedLookup = issued.ToDictionary(x => x.EnrollmentId);

        var rows = new List<CompletionEligibilityDto>(enrollments.Count);
        foreach (var enrollment in enrollments)
        {
            var attendance = await AttendanceCertificateEligibility.ComputeAsync(
                db, enrollment.ClassId, enrollment.StudentUserId, cancellationToken);
            var grades = await StudentFinalGrade.ComputeAsync(
                db, courseClass, enrollment.StudentUserId, cancellationToken);
            issuedLookup.TryGetValue(enrollment.Id, out var cert);

            var statusOk = enrollment.Status == EnrollmentStatus.Completed;
            var attendanceOk = attendance.OccurrenceCount > 0 && attendance.AttendancePercent >= requiredAttendance;
            var gradeOk = grades.FinalPercent >= requiredFinal;
            rows.Add(new CompletionEligibilityDto(
                enrollment.Id,
                enrollment.StudentUserId,
                enrollment.Student?.FullName ?? "",
                enrollment.Student?.Email ?? "",
                enrollment.Status.ToString(),
                attendance.AttendancePercent,
                attendance.PresentOrExcusedCount,
                attendance.OccurrenceCount,
                requiredAttendance,
                grades.FinalPercent,
                requiredFinal,
                grades.HomeworkPercent,
                grades.QuizPercent,
                statusOk && attendanceOk && gradeOk,
                statusOk,
                attendanceOk,
                gradeOk,
                cert?.Id,
                cert?.SerialNumber));
        }

        return ServiceResult<List<CompletionEligibilityDto>>.Ok(rows);
    }
}

public record VerifyCertificateQuery(string SerialNumber, string? Hash = null)
    : IRequest<ServiceResult<CertificatePublicVerifyDto>>;

public class VerifyCertificateQueryHandler(IAppDbContext db)
    : IRequestHandler<VerifyCertificateQuery, ServiceResult<CertificatePublicVerifyDto>>
{
    public async Task<ServiceResult<CertificatePublicVerifyDto>> Handle(
        VerifyCertificateQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SerialNumber))
            return ServiceResult<CertificatePublicVerifyDto>.Failed("Serial code is required.");

        var serial = request.SerialNumber.Trim().ToUpperInvariant();
        var cert = await db.Certificates.AsNoTracking()
            .FirstOrDefaultAsync(c => c.SerialNumber == serial, cancellationToken);
        if (cert is null)
            return ServiceResult<CertificatePublicVerifyDto>.NotFound("Certificate not found for this code.");

        bool? hashMatches = null;
        if (!string.IsNullOrWhiteSpace(request.Hash))
        {
            hashMatches = string.Equals(
                cert.PayloadHash,
                request.Hash.Trim(),
                StringComparison.OrdinalIgnoreCase);
        }

        var fingerprint = cert.PayloadHash.Length <= 12
            ? cert.PayloadHash
            : $"{cert.PayloadHash[..8]}…{cert.PayloadHash[^4..]}";

        return ServiceResult<CertificatePublicVerifyDto>.Ok(new CertificatePublicVerifyDto(
            Valid: true,
            cert.SerialNumber,
            cert.Type.ToString(),
            cert.StudentName,
            cert.ClassTitle,
            cert.IssuedAt,
            cert.AttendancePercent,
            cert.FinalPercent,
            fingerprint,
            hashMatches));
    }
}

public record GetCertificatePdfQuery(int CertificateId)
    : IRequest<ServiceResult<CertificatePdfFileDto>>;

public class GetCertificatePdfQueryHandler(IAppDbContext db, ICertificatePdfGenerator pdf)
    : IRequestHandler<GetCertificatePdfQuery, ServiceResult<CertificatePdfFileDto>>
{
    public async Task<ServiceResult<CertificatePdfFileDto>> Handle(
        GetCertificatePdfQuery request,
        CancellationToken cancellationToken)
    {
        var cert = await db.Certificates.FirstOrDefaultAsync(c => c.Id == request.CertificateId, cancellationToken);
        if (cert is null)
            return ServiceResult<CertificatePdfFileDto>.NotFound("Certificate not found.");

        return CertificateMaps.TryToPdf(cert, pdf);
    }
}

public record GetCertificatePdfBySerialQuery(string SerialNumber)
    : IRequest<ServiceResult<CertificatePdfFileDto>>;

public class GetCertificatePdfBySerialQueryHandler(IAppDbContext db, ICertificatePdfGenerator pdf)
    : IRequestHandler<GetCertificatePdfBySerialQuery, ServiceResult<CertificatePdfFileDto>>
{
    public async Task<ServiceResult<CertificatePdfFileDto>> Handle(
        GetCertificatePdfBySerialQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SerialNumber))
            return ServiceResult<CertificatePdfFileDto>.Failed("Serial is required.");

        var serial = request.SerialNumber.Trim();
        var cert = await db.Certificates.FirstOrDefaultAsync(c => c.SerialNumber == serial, cancellationToken);
        if (cert is null)
            return ServiceResult<CertificatePdfFileDto>.NotFound("Certificate not found.");

        return CertificateMaps.TryToPdf(cert, pdf);
    }
}

internal static class CertificateIssuePersistence
{
    public static async Task<ServiceResult<CertificateDto>> PersistIssuedAsync(
        IAppDbContext db,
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
        catch (DbUpdateException)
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
        IAppDbContext db,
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
        IAppDbContext db,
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
        IAppDbContext db,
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
