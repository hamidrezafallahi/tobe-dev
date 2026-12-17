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

public class GetCertificatesQueryHandler(IUnitOfWork db)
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
            .OrderByDescending(c => c.IssuedAt).ThenByDescending(c => c.Id)
            .Take(200)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<CertificateDto>>.Ok(rows.Select(CertificateMaps.ToDto).ToList());
    }
}

public class GetCertificateEligibilityQueryHandler(
    IUnitOfWork db,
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
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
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

public class GetCompletionEligibilityQueryHandler(
    IUnitOfWork db,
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
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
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

public class VerifyCertificateQueryHandler(IUnitOfWork db)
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

public class GetCertificatePdfQueryHandler(IUnitOfWork db, ICertificatePdfGenerator pdf)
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

public class GetCertificatePdfBySerialQueryHandler(IUnitOfWork db, ICertificatePdfGenerator pdf)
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


