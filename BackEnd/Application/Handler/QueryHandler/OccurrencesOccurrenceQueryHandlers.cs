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
            items.Select(o => OccurrenceMap.ToDto(o, courseClass.Title)).ToList());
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
            .Select(c => new { c.Id, c.Title })
            .ToListAsync(cancellationToken);
        if (classes.Count == 0)
            return ServiceResult<List<ClassSessionOccurrenceDto>>.Ok([]);

        var classIds = classes.Select(c => c.Id).ToList();
        var titles = classes.ToDictionary(c => c.Id, c => c.Title);

        var occQuery = db.ClassSessionOccurrences.Where(o => classIds.Contains(o.ClassId));
        if (request.FromUtc is DateTime from)
            occQuery = occQuery.Where(o => o.StartsAtUtc >= from);
        if (request.ToUtc is DateTime to)
            occQuery = occQuery.Where(o => o.StartsAtUtc < to);

        var items = await occQuery
            .OrderBy(o => o.StartsAtUtc)
            .ToListAsync(cancellationToken);

        var openSessions = await db.LiveSessions
            .Where(s => classIds.Contains(s.ClassId) && s.Status == LiveSessionStatus.Open)
            .Select(s => new { s.ClassId, s.Id })
            .ToListAsync(cancellationToken);
        var openByClass = openSessions
            .GroupBy(s => s.ClassId)
            .ToDictionary(g => g.Key, g => g.First().Id);

        return ServiceResult<List<ClassSessionOccurrenceDto>>.Ok(
            items.Select(o =>
            {
                var liveId = o.LiveSessionId
                    ?? (openByClass.TryGetValue(o.ClassId, out var openId) ? openId : null);
                return OccurrenceMap.ToDto(o, titles.GetValueOrDefault(o.ClassId), liveId);
            }).ToList());
    }
}


