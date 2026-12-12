using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Occurrences;

public class GetClassOccurrencesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassOccurrencesQuery, ServiceResult<List<ClassSessionOccurrenceDto>>>
{
    public async Task<ServiceResult<List<ClassSessionOccurrenceDto>>> Handle(
        GetClassOccurrencesQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassSessionOccurrenceDto>>.NotFound("Class not found.");

        var query = db.ClassSessionOccurrences.Where(o => o.ClassId == request.ClassId);
        if (request.FromUtc is DateTime from)
            query = query.Where(o => o.StartsAtUtc >= from);
        if (request.ToUtc is DateTime to)
            query = query.Where(o => o.StartsAtUtc < to);

        var items = await query
            .OrderBy(o => o.StartsAtUtc)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassSessionOccurrenceDto>>.Ok(
            items.Select(o => OccurrenceMap.ToDto(o, courseClass.Title, deliveryMode: courseClass.DeliveryMode)).ToList());
    }
}

public class GetMyOccurrencesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyOccurrencesQuery, ServiceResult<List<ClassSessionOccurrenceDto>>>
{
    public async Task<ServiceResult<List<ClassSessionOccurrenceDto>>> Handle(
        GetMyOccurrencesQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassSessionOccurrenceDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var classQuery = db.CourseClasses.AsQueryable();
        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            classQuery = classQuery.Where(c => c.Enrollments.Any(e =>
                e.StudentUserId == request.UserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended)));
        }
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
        {
            classQuery = classQuery.Where(c => c.TeacherUserId == request.UserId);
        }

        var classes = await classQuery
            .Select(c => new { c.Id, c.Title, c.DeliveryMode })
            .ToListAsync(cancellationToken);
        if (classes.Count == 0)
            return ServiceResult<List<ClassSessionOccurrenceDto>>.Ok([]);

        var classIds = classes.Select(c => c.Id).ToList();
        var titles = classes.ToDictionary(c => c.Id, c => c.Title);
        var deliveryModes = classes.ToDictionary(c => c.Id, c => c.DeliveryMode);

        var occQuery = db.ClassSessionOccurrences.Where(o => classIds.Contains(o.ClassId));
        if (request.FromUtc is DateTime from)
            occQuery = occQuery.Where(o => o.StartsAtUtc >= from);
        if (request.ToUtc is DateTime to)
            occQuery = occQuery.Where(o => o.StartsAtUtc < to);

        var items = await occQuery
            .Include(o => o.SourceSchedule)
            .OrderBy(o => o.StartsAtUtc)
            .ToListAsync(cancellationToken);

        var openSessions = await db.LiveSessions
            .Where(s => classIds.Contains(s.ClassId) && s.Status == LiveSessionStatus.Open)
            .Select(s => new { s.ClassId, s.Id })
            .ToListAsync(cancellationToken);
        var openByClass = openSessions
            .GroupBy(s => s.ClassId)
            .ToDictionary(g => g.Key, g => g.First().Id);

        var now = DateTime.UtcNow;
        return ServiceResult<List<ClassSessionOccurrenceDto>>.Ok(
            items.Select(o =>
            {
                var hasOpen = openByClass.TryGetValue(o.ClassId, out var openId);
                var liveId = o.LiveSessionId ?? (hasOpen ? openId : null);
                // Live = the class's open room is this occurrence's own, or (unlinked) it is running right now.
                var isLive = hasOpen && (o.LiveSessionId == openId
                    || o.LiveSessionId is null && o.StartsAtUtc <= now && o.EndsAtUtc >= now);
                return OccurrenceMap.ToDto(o, titles.GetValueOrDefault(o.ClassId), liveId, isLive, deliveryModes[o.ClassId]);
            }).ToList());
    }
}



public class GetClassPlanningSummaryQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassPlanningSummaryQuery, ServiceResult<ClassPlanningSummaryDto>>
{
    public async Task<ServiceResult<ClassPlanningSummaryDto>> Handle(GetClassPlanningSummaryQuery request, CancellationToken ct)
    {
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.ActorUserId && u.IsActive && !u.IsDeleted, ct);
        if (actor is null || (!RoleNames.HasStaffAccess(actor.Role.Name) && actor.Role.Name != RoleNames.Teacher))
            return ServiceResult<ClassPlanningSummaryDto>.Forbidden("Only active staff or the assigned teacher can view the class plan.");

        var staff = RoleNames.HasStaffAccess(actor.Role.Name);
        var row = await db.CourseClasses.AsNoTracking()
            .Where(c => c.Id == request.ClassId && (staff || c.TeacherUserId == actor.Id))
            .Select(c => new
            {
                c.Id, c.IsActive, c.PlannedSessionCount, c.SessionDurationMinutes,
                TermStatus = c.Term.Status, TermStart = c.Term.StartDate, TermEnd = c.Term.EndDate,
                NonCancelled = db.ClassSessionOccurrences.Count(o => o.ClassId == c.Id && o.Status != OccurrenceStatus.Cancelled),
                Cancelled = db.ClassSessionOccurrences.Count(o => o.ClassId == c.Id && o.Status == OccurrenceStatus.Cancelled)
            }).FirstOrDefaultAsync(ct);
        if (row is null)
            return ServiceResult<ClassPlanningSummaryDto>.NotFound("Class not found or not assigned to you.");

        return ServiceResult<ClassPlanningSummaryDto>.Ok(new ClassPlanningSummaryDto(
            row.Id, row.IsActive, row.TermStatus.ToString(), row.TermStart, row.TermEnd,
            row.PlannedSessionCount, row.SessionDurationMinutes, row.NonCancelled, row.Cancelled,
            row.PlannedSessionCount is int count ? Math.Max(0, count - row.NonCancelled) : null));
    }
}
