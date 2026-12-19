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

public class GetOccurrenceAttendanceQueryHandler(IUnitOfWork db)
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
            .OrderBy(e => (e.Student.FirstName + " " + e.Student.LastName))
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
                (e.Student.FirstName + " " + e.Student.LastName),
                e.Student.Email ?? "",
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

public class GetLiveAttendanceSuggestionsQueryHandler(IUnitOfWork db)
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

public class GetClassAttendanceReportQueryHandler(IUnitOfWork db)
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


