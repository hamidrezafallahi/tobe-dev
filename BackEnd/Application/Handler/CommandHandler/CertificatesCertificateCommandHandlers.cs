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

public class IssueAttendanceCertificateCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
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

        var result = await CertificateIssuePersistence.PersistIssuedAsync(db, auditLog, cert, request.CurrentUserId, cancellationToken);
        if (cert.Id > 0)
            await notifier.CertificateIssuedAsync(cert.Id, cert.SerialNumber, enrollment.StudentUserId, enrollment.Class?.Title);
        return result;
    }
}

public class IssueCompletionCertificateCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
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

        var result = await CertificateIssuePersistence.PersistIssuedAsync(db, auditLog, cert, request.CurrentUserId, cancellationToken);
        if (cert.Id > 0)
            await notifier.CertificateIssuedAsync(cert.Id, cert.SerialNumber, enrollment.StudentUserId, enrollment.Class?.Title);
        return result;
    }
}


