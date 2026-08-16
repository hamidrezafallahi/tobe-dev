using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.DirectorDashboard;

public record GetDirectorDashboardQuery(int TermId) : IRequest<ServiceResult<DirectorDashboardDto>>;

public class GetDirectorDashboardQueryHandler(IAppDbContext db)
    : IRequestHandler<GetDirectorDashboardQuery, ServiceResult<DirectorDashboardDto>>
{
    internal const int FillRiskPercent = 90;
    internal const int LowAttendancePercent = 70;

    public async Task<ServiceResult<DirectorDashboardDto>> Handle(
        GetDirectorDashboardQuery request,
        CancellationToken cancellationToken)
    {
        if (request.TermId <= 0)
            return ServiceResult<DirectorDashboardDto>.Failed("Term is required.");

        var term = await db.AcademicTerms
            .FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<DirectorDashboardDto>.NotFound("Term not found.");

        var classes = await db.CourseClasses
            .Where(c => c.TermId == term.Id)
            .OrderBy(c => c.Title)
            .ToListAsync(cancellationToken);
        var classIds = classes.Select(c => c.Id).ToList();

        var enrollments = classIds.Count == 0
            ? []
            : await db.ClassEnrollments
                .Where(e => classIds.Contains(e.ClassId))
                .ToListAsync(cancellationToken);

        var occurrences = classIds.Count == 0
            ? []
            : await db.ClassSessionOccurrences
                .Where(o => classIds.Contains(o.ClassId) && o.Status != OccurrenceStatus.Cancelled)
                .ToListAsync(cancellationToken);
        var occurrenceIds = occurrences.Select(o => o.Id).ToList();

        var marks = occurrenceIds.Count == 0
            ? []
            : await db.AttendanceRecords
                .Where(a => occurrenceIds.Contains(a.OccurrenceId))
                .ToListAsync(cancellationToken);

        var enrollmentIds = enrollments.Select(e => e.Id).ToList();
        var invoices = enrollmentIds.Count == 0
            ? []
            : await db.Invoices
                .Include(i => i.Payments)
                .Where(i =>
                    i.EnrollmentId != null
                    && enrollmentIds.Contains(i.EnrollmentId.Value)
                    && i.Status != InvoiceStatus.Draft
                    && i.Status != InvoiceStatus.Void)
                .ToListAsync(cancellationToken);

        var active = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
        var dropped = enrollments.Count(e => e.Status == EnrollmentStatus.Dropped);
        var seatCapacity = classes.Sum(c => c.Capacity);
        var presentOrExcused = marks.Count(m =>
            m.Status is AttendanceStatus.Present or AttendanceStatus.Excused);

        var invoicedNet = invoices.Sum(i => i.NetAmount);
        var paidTotal = invoices.Sum(i => i.PaidAmount);
        var remaining = invoices.Sum(i => i.RemainingAmount);
        var overdue = invoices.Where(i => i.Status == InvoiceStatus.Overdue).ToList();

        var rows = classes.Select(cls =>
        {
            var classEnrollments = enrollments.Where(e => e.ClassId == cls.Id).ToList();
            var classActive = classEnrollments.Count(e => e.Status == EnrollmentStatus.Active);
            var classDropped = classEnrollments.Count(e => e.Status == EnrollmentStatus.Dropped);
            var classOccIds = occurrences.Where(o => o.ClassId == cls.Id).Select(o => o.Id).ToHashSet();
            var classMarks = marks.Where(m => classOccIds.Contains(m.OccurrenceId)).ToList();
            var classPresent = classMarks.Count(m =>
                m.Status is AttendanceStatus.Present or AttendanceStatus.Excused);
            var classEnrollmentIds = classEnrollments.Select(e => e.Id).ToHashSet();
            var classInvoices = invoices
                .Where(i => i.EnrollmentId is int eid && classEnrollmentIds.Contains(eid))
                .ToList();
            var classRemaining = classInvoices.Sum(i => i.RemainingAmount);
            var classOverdueRemaining = classInvoices
                .Where(i => i.Status == InvoiceStatus.Overdue)
                .Sum(i => i.RemainingAmount);
            var fill = GradebookPolicy.ItemPercent(classActive, cls.Capacity);
            var attendance = GradebookPolicy.ItemPercent(classPresent, classMarks.Count);
            var atRisk = fill >= FillRiskPercent
                || (classMarks.Count > 0 && attendance < LowAttendancePercent)
                || classOverdueRemaining > 0;
            return new DirectorDashboardClassRowDto(
                cls.Id,
                cls.Title,
                cls.Capacity,
                classActive,
                fill,
                attendance,
                classRemaining,
                classDropped,
                atRisk);
        }).ToList();

        return ServiceResult<DirectorDashboardDto>.Ok(new DirectorDashboardDto(
            term.Id,
            term.Name,
            term.Code,
            new DirectorDashboardCapacityDto(
                classes.Count,
                seatCapacity,
                active,
                GradebookPolicy.ItemPercent(active, seatCapacity)),
            new DirectorDashboardAttendanceDto(
                occurrences.Count,
                marks.Count,
                presentOrExcused,
                GradebookPolicy.ItemPercent(presentOrExcused, marks.Count)),
            new DirectorDashboardCollectionsDto(
                FeePlan.DefaultCurrency,
                invoicedNet,
                paidTotal,
                remaining,
                overdue.Count,
                overdue.Sum(i => i.RemainingAmount)),
            new DirectorDashboardChurnDto(
                active,
                dropped,
                GradebookPolicy.ItemPercent(dropped, active + dropped)),
            rows));
    }
}
