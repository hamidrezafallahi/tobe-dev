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

public class GetClassesQueryHandler(IUnitOfWork db) : IRequestHandler<GetClassesQuery, ServiceResult<List<CourseClassDto>>>
{
    public async Task<ServiceResult<List<CourseClassDto>>> Handle(GetClassesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new CourseClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.TeacherUserId,
                c.Teacher != null ? (c.Teacher.FirstName + " " + c.Teacher.LastName) : null,
                c.IsActive,
                c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active),
                c.TermId,
                c.Term.Name,
                c.Term.Code,
                null,
                null,
                0,
                0,
                null,
                c.DeliveryMode.ToString(),
                c.Format.ToString(),
                c.ProgramId,
                c.PlannedSessionCount,
                c.SessionDurationMinutes,
                c.SyllabusSummary,
                c.Program != null ? c.Program.Name : null))
            .ToListAsync(cancellationToken);

        // Legacy display is optional metadata, not part of the Program/Class projection.
        if (db.CourseClasses.HasLegacyCourseLink)
        {
            var legacy = await db.CourseClasses.AsNoTracking().Where(c => c.CourseId != null)
                .Select(c => new { c.Id, c.CourseId, CourseName = c.Course != null ? c.Course.Name : null })
                .ToDictionaryAsync(c => c.Id, cancellationToken);
            items = items.Select(i => legacy.TryGetValue(i.Id, out var link)
                ? i with { CourseId = link.CourseId, CourseName = link.CourseName } : i).ToList();
        }

        // Redesign: waitlist, unpaid seats and next session on every class row.
        var now = DateTime.UtcNow;
        var waitlist = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered)
            .GroupBy(w => w.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count, cancellationToken);
        var pending = await db.ClassEnrollments.AsNoTracking()
            .Where(e => e.Status == EnrollmentStatus.PendingPayment)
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

        return ServiceResult<List<CourseClassDto>>.Ok(items);
    }
}

public class GetClassByIdQueryHandler(IUnitOfWork db) : IRequestHandler<GetClassByIdQuery, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(GetClassByIdQuery request, CancellationToken cancellationToken)
    {
        var query = db.CourseClasses
            .Include(x => x.Teacher).Include(x => x.Term).Include(x => x.Program)
            .Include(x => x.Enrollments).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(x => x.Course);
        var c = await query.FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (c is null)
            return ServiceResult<CourseClassDto>.NotFound("Class not found.");

        return ServiceResult<CourseClassDto>.Ok(ClassMap.MapClass(c));
    }
}

public class GetClassEnrollmentsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassEnrollmentsQuery, ServiceResult<List<ClassEnrollmentDto>>>
{
    public async Task<ServiceResult<List<ClassEnrollmentDto>>> Handle(
        GetClassEnrollmentsQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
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

public class GetClassSchedulesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassSchedulesQuery, ServiceResult<List<ClassScheduleDto>>>
{
    public async Task<ServiceResult<List<ClassScheduleDto>>> Handle(GetClassSchedulesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.ClassSchedules
            .Where(s => s.ClassId == request.ClassId)
            .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new ClassScheduleDto(
                s.Id, s.ClassId, s.DayOfWeek, s.StartTime, s.EndTime, s.RoomOrOnlineNote, s.RecurringDescription))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassScheduleDto>>.Ok(items);
    }
}

public class GetMyClassesQueryHandler(IUnitOfWork db) : IRequestHandler<GetMyClassesQuery, ServiceResult<List<MyClassDto>>>
{
    public async Task<ServiceResult<List<MyClassDto>>> Handle(GetMyClassesQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<MyClassDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var query = db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .AsQueryable();

        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Enrollments.Any(e =>
                e.StudentUserId == request.UserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended)));
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.TeacherUserId == request.UserId);

        var classes = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).ToListAsync(cancellationToken);
        var classIds = classes.Select(c => c.Id).ToList();
        var openSessions = await db.LiveSessions
            .Where(s => classIds.Contains(s.ClassId) && s.Status == LanguageInstitute.Domain.Enums.LiveSessionStatus.Open)
            .ToListAsync(cancellationToken);

        var items = classes.Select(c =>
        {
            var live = openSessions.FirstOrDefault(s => s.ClassId == c.Id);
            return new MyClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.TeacherUserId,
                c.Teacher?.FullName,
                c.IsActive,
                c.Enrollments.Count(e => e.CountsTowardCapacity),
                live is not null,
                live?.Id,
                c.TermId,
                c.Term?.Name,
                c.DeliveryMode.ToString(),
                c.Format.ToString());
        }).ToList();

        return ServiceResult<List<MyClassDto>>.Ok(items);
    }
}


