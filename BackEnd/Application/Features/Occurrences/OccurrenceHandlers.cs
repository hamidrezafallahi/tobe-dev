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

public record GetClassOccurrencesQuery(int ClassId, DateTime? FromUtc, DateTime? ToUtc)
    : IRequest<ServiceResult<List<ClassSessionOccurrenceDto>>>;

public class GetClassOccurrencesQueryHandler(IAppDbContext db)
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

public record GetMyOccurrencesQuery(int UserId, DateTime? FromUtc, DateTime? ToUtc)
    : IRequest<ServiceResult<List<ClassSessionOccurrenceDto>>>;

public class GetMyOccurrencesQueryHandler(IAppDbContext db)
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

public record GenerateClassOccurrencesCommand(
    int ClassId,
    int WeeksAhead,
    int? CurrentUserId) : IRequest<ServiceResult<GenerateOccurrencesResultDto>>;

public class GenerateClassOccurrencesCommandValidator : AbstractValidator<GenerateClassOccurrencesCommand>
{
    public GenerateClassOccurrencesCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.WeeksAhead).InclusiveBetween(1, 12);
    }
}

public class GenerateClassOccurrencesCommandHandler(IAppDbContext db)
    : IRequestHandler<GenerateClassOccurrencesCommand, ServiceResult<GenerateOccurrencesResultDto>>
{
    public async Task<ServiceResult<GenerateOccurrencesResultDto>> Handle(
        GenerateClassOccurrencesCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .Include(c => c.Schedules)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<GenerateOccurrencesResultDto>.NotFound("Class not found.");

        var schedules = courseClass.Schedules.Where(s => !s.IsDeleted).ToList();
        if (schedules.Count == 0)
            return ServiceResult<GenerateOccurrencesResultDto>.Failed(
                "Class has no schedules to materialize.");

        var fromDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var toExclusive = fromDate.AddDays(request.WeeksAhead * 7);

        IReadOnlyList<SessionOccurrenceGenerator.PlannedSlot> planned;
        try
        {
            planned = SessionOccurrenceGenerator.Plan(schedules, fromDate, request.WeeksAhead);
        }
        catch (DomainException ex)
        {
            return ServiceResult<GenerateOccurrencesResultDto>.Failed(ex.Message);
        }

        var windowStart = DateTime.SpecifyKind(fromDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var windowEnd = DateTime.SpecifyKind(toExclusive.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        var existing = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == request.ClassId
                        && o.StartsAtUtc >= windowStart
                        && o.StartsAtUtc < windowEnd)
            .ToListAsync(cancellationToken);
        var existingStarts = existing.Select(o => o.StartsAtUtc).ToHashSet();

        var maxSeq = await db.ClassSessionOccurrences
            .Where(o => o.ClassId == request.ClassId)
            .Select(o => (int?)o.SequenceNo)
            .MaxAsync(cancellationToken) ?? 0;

        var created = new List<ClassSessionOccurrence>();
        var skipped = 0;
        foreach (var slot in planned)
        {
            if (existingStarts.Contains(slot.StartsAtUtc))
            {
                skipped++;
                continue;
            }

            maxSeq++;
            ClassSessionOccurrence occurrence;
            try
            {
                occurrence = ClassSessionOccurrence.Create(
                    slot.ClassId,
                    slot.StartsAtUtc,
                    slot.EndsAtUtc,
                    maxSeq,
                    slot.SourceScheduleId,
                    currentUserId: request.CurrentUserId);
            }
            catch (DomainException ex)
            {
                return ServiceResult<GenerateOccurrencesResultDto>.Failed(ex.Message);
            }

            db.ClassSessionOccurrences.Add(occurrence);
            created.Add(occurrence);
            existingStarts.Add(slot.StartsAtUtc);
        }

        if (created.Count > 0)
            await db.SaveChangesAsync(cancellationToken);

        var allInWindow = existing
            .Concat(created)
            .OrderBy(o => o.StartsAtUtc)
            .Select(o => OccurrenceMap.ToDto(o, courseClass.Title))
            .ToList();

        return ServiceResult<GenerateOccurrencesResultDto>.Ok(new GenerateOccurrencesResultDto(
            request.ClassId,
            request.WeeksAhead,
            fromDate,
            toExclusive,
            created.Count,
            skipped,
            allInWindow));
    }
}

internal static class OccurrenceMap
{
    public static ClassSessionOccurrenceDto ToDto(
        ClassSessionOccurrence o,
        string? classTitle,
        int? liveSessionIdOverride = null) => new(
        o.Id,
        o.ClassId,
        classTitle,
        o.StartsAtUtc,
        o.EndsAtUtc,
        o.SequenceNo,
        o.SourceScheduleId,
        o.Status.ToString(),
        liveSessionIdOverride ?? o.LiveSessionId,
        o.TitleOverride,
        o.IsMakeup);
}
