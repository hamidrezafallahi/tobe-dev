using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Waitlist;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Classes;

public class GetClassesQueryHandler(IUnitOfWork db) : IRequestHandler<GetClassesQuery, ServiceResult<List<ClassDto>>>
{
    public async Task<ServiceResult<List<ClassDto>>> Handle(GetClassesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.Classes
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Course)
            .Include(c => c.Enrollments)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new ClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.TeacherUserId,
                c.Teacher != null ? (c.Teacher.FirstName + " " + c.Teacher.LastName) : null,
                c.IsActive,
                c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                c.TermId,
                c.Term.Name,
                c.Term.Code,
                c.CourseId,
                c.Course.Name,
                0,
                0,
                null,
                c.DeliveryMode.ToString(),
                c.Format.ToString(),
                c.PlannedSessionCount,
                c.SessionDurationMinutes,
                c.SyllabusSummary))
            .ToListAsync(cancellationToken);

        var classIds = items.Select(i => i.Id).ToList();
        var now = DateTime.UtcNow;
        var waitlist = await db.WaitlistEntries.AsNoTracking()
            .Where(w => classIds.Contains(w.ClassId) && w.Status == WaitlistStatus.Waiting)
            .GroupBy(w => w.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count, cancellationToken);
        var pending = await db.ClassEnrollments.AsNoTracking()
            .Where(e => classIds.Contains(e.ClassId) && e.Status == EnrollmentStatus.PendingPayment)
            .GroupBy(e => e.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count, cancellationToken);
        var next = await db.ClassSessionOccurrences.AsNoTracking()
            .Where(o => o.Status != OccurrenceStatus.Cancelled && o.EndsAtUtc > now)
            .GroupBy(o => o.ClassId)
            .Select(g => new { ClassId = g.Key, At = g.Min(o => o.StartsAtUtc) })
            .ToDictionaryAsync(x => x.ClassId, x => x.At, cancellationToken);
        items = items.Select(i => i with
        {
            WaitlistCount = waitlist.GetValueOrDefault(i.Id),
            PendingPaymentCount = pending.GetValueOrDefault(i.Id),
            NextSessionAtUtc = next.TryGetValue(i.Id, out var at) ? at : null
        }).ToList();

        return ServiceResult<List<ClassDto>>.Ok(items);
    }
}

public class GetClassByIdQueryHandler(IUnitOfWork db) : IRequestHandler<GetClassByIdQuery, ServiceResult<ClassDto>>
{
    public async Task<ServiceResult<ClassDto>> Handle(GetClassByIdQuery request, CancellationToken cancellationToken)
    {
        var c = await db.Classes
            .Include(x => x.Teacher)
            .Include(x => x.Term)
            .Include(x => x.Course)
            .Include(x => x.Enrollments)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (c is null)
            return ServiceResult<ClassDto>.NotFound("Class not found.");

        return ServiceResult<ClassDto>.Ok(ClassMap.MapClass(c));
    }
}

public class GetClassEnrollmentsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassEnrollmentsQuery, ServiceResult<List<ClassEnrollmentDto>>>
{
    public async Task<ServiceResult<List<ClassEnrollmentDto>>> Handle(
        GetClassEnrollmentsQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.Classes.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
            return ServiceResult<List<ClassEnrollmentDto>>.NotFound("Class not found.");

        var query = db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId);

        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<EnrollmentStatus>(request.Status, true, out var status))
            query = query.Where(e => e.Status == status);

        var items = await query
            .OrderByDescending(e => e.EnrolledAt).ThenByDescending(e => e.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassEnrollmentDto>>.Ok(
            items.Select(e => EnrollmentMap.ToDto(e, (e.Student.FirstName + " " + e.Student.LastName), e.Student.Email)).ToList());
    }
}

public class GetEnrollmentAuditQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetEnrollmentAuditQuery, ServiceResult<List<EnrollmentStatusChangeDto>>>
{
    public async Task<ServiceResult<List<EnrollmentStatusChangeDto>>> Handle(
        GetEnrollmentAuditQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.ClassEnrollments.AnyAsync(e => e.Id == request.EnrollmentId, cancellationToken))
            return ServiceResult<List<EnrollmentStatusChangeDto>>.NotFound("Enrollment not found.");

        var items = await db.EnrollmentStatusChanges
            .Where(c => c.EnrollmentId == request.EnrollmentId)
            .OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id)
            .Select(c => new EnrollmentStatusChangeDto(
                c.Id,
                c.EnrollmentId,
                c.FromStatus.HasValue ? c.FromStatus.Value.ToString() : null,
                c.ToStatus.ToString(),
                c.Note,
                c.ChangedAt,
                c.CreatedBy))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<EnrollmentStatusChangeDto>>.Ok(items);
    }
}

public enum EnrollmentTransitionAction
{
    Activate,
    Drop,
    Suspend,
    Resume,
    Complete
}
