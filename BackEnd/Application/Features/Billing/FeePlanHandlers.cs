using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public record GetFeePlansQuery(int? CourseId, int? ClassId, int? TermId)
    : IRequest<ServiceResult<List<FeePlanDto>>>;

public class GetFeePlansQueryHandler(IAppDbContext db)
    : IRequestHandler<GetFeePlansQuery, ServiceResult<List<FeePlanDto>>>
{
    public async Task<ServiceResult<List<FeePlanDto>>> Handle(
        GetFeePlansQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.FeePlans
            .Include(p => p.Course)
            .Include(p => p.Class)
            .Include(p => p.Term)
            .AsQueryable();
        if (request.CourseId is > 0)
            query = query.Where(p => p.CourseId == request.CourseId);
        if (request.ClassId is > 0)
            query = query.Where(p => p.ClassId == request.ClassId);
        if (request.TermId is > 0)
            query = query.Where(p => p.TermId == request.TermId);

        var rows = await query
            .OrderBy(p => p.Title)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<FeePlanDto>>.Ok(rows.Select(FeePlanMapper.ToDto).ToList());
    }
}

public record ResolveClassFeePlanQuery(int ClassId)
    : IRequest<ServiceResult<ResolvedFeePlanDto>>;

public class ResolveClassFeePlanQueryHandler(IAppDbContext db)
    : IRequestHandler<ResolveClassFeePlanQuery, ServiceResult<ResolvedFeePlanDto>>
{
    public async Task<ServiceResult<ResolvedFeePlanDto>> Handle(
        ResolveClassFeePlanQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ResolvedFeePlanDto>.NotFound("Class not found.");

        var resolved = await FeePlanResolver.ResolveAsync(db, courseClass, cancellationToken);
        return ServiceResult<ResolvedFeePlanDto>.Ok(resolved);
    }
}

public record UpsertFeePlanCommand(
    int? CourseId,
    int? ClassId,
    int? TermId,
    string Title,
    decimal Amount,
    string? Currency,
    int CurrentUserId)
    : IRequest<ServiceResult<FeePlanDto>>;

public class UpsertFeePlanCommandHandler(IAppDbContext db)
    : IRequestHandler<UpsertFeePlanCommand, ServiceResult<FeePlanDto>>
{
    public async Task<ServiceResult<FeePlanDto>> Handle(
        UpsertFeePlanCommand request,
        CancellationToken cancellationToken)
    {
        var hasClass = request.ClassId is > 0;
        var hasCourse = request.CourseId is > 0;
        if (hasClass == hasCourse)
            return ServiceResult<FeePlanDto>.Failed("Provide either classId or courseId.");

        if (hasClass)
        {
            var courseClass = await db.CourseClasses
                .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
            if (courseClass is null)
                return ServiceResult<FeePlanDto>.NotFound("Class not found.");

            if (request.TermId is > 0 && request.TermId != courseClass.TermId)
                return ServiceResult<FeePlanDto>.Failed("Term must match the class term.");

            var existing = await db.FeePlans
                .FirstOrDefaultAsync(p => p.ClassId == request.ClassId, cancellationToken);
            try
            {
                if (existing is null)
                {
                    existing = FeePlan.ForClass(
                        request.ClassId!.Value,
                        request.Title,
                        request.Amount,
                        courseClass.TermId,
                        request.Currency,
                        request.CurrentUserId);
                    db.FeePlans.Add(existing);
                }
                else
                {
                    existing.Update(request.Title, request.Amount, request.Currency, request.CurrentUserId);
                }
            }
            catch (DomainException ex)
            {
                return ServiceResult<FeePlanDto>.Failed(ex.Message);
            }

            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<FeePlanDto>.Ok(await FeePlanMapper.LoadAsync(db, existing.Id, cancellationToken));
        }

        if (request.TermId is > 0)
        {
            var termExists = await db.AcademicTerms
                .AnyAsync(t => t.Id == request.TermId, cancellationToken);
            if (!termExists)
                return ServiceResult<FeePlanDto>.NotFound("Term not found.");
        }
        else if (request.TermId is <= 0)
        {
            return ServiceResult<FeePlanDto>.Failed("Term is invalid.");
        }

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);
        if (course is null)
            return ServiceResult<FeePlanDto>.NotFound("Course not found.");

        var termId = request.TermId is > 0 ? request.TermId : null;
        var courseRow = await db.FeePlans.FirstOrDefaultAsync(
            p => p.CourseId == request.CourseId && p.TermId == termId,
            cancellationToken);
        try
        {
            if (courseRow is null)
            {
                courseRow = FeePlan.ForCourse(
                    request.CourseId!.Value,
                    request.Title,
                    request.Amount,
                    termId,
                    request.Currency,
                    request.CurrentUserId);
                db.FeePlans.Add(courseRow);
            }
            else
            {
                courseRow.Update(request.Title, request.Amount, request.Currency, request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<FeePlanDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<FeePlanDto>.Ok(await FeePlanMapper.LoadAsync(db, courseRow.Id, cancellationToken));
    }
}

internal static class FeePlanResolver
{
    public const string SourceNone = "None";
    public const string SourceClass = "Class";
    public const string SourceCourseTerm = "CourseTerm";
    public const string SourceCourse = "Course";

    public static async Task<ResolvedFeePlanDto> ResolveAsync(
        IAppDbContext db,
        CourseClass courseClass,
        CancellationToken cancellationToken)
    {
        var classPlan = await db.FeePlans
            .FirstOrDefaultAsync(p => p.ClassId == courseClass.Id, cancellationToken);
        if (classPlan is not null)
            return Map(courseClass.Id, classPlan, SourceClass);

        if (courseClass.CourseId is int courseId)
        {
            var termPlan = await db.FeePlans.FirstOrDefaultAsync(
                p => p.CourseId == courseId && p.TermId == courseClass.TermId,
                cancellationToken);
            if (termPlan is not null)
                return Map(courseClass.Id, termPlan, SourceCourseTerm);

            var courseDefault = await db.FeePlans.FirstOrDefaultAsync(
                p => p.CourseId == courseId && p.TermId == null,
                cancellationToken);
            if (courseDefault is not null)
                return Map(courseClass.Id, courseDefault, SourceCourse);
        }

        return new ResolvedFeePlanDto(courseClass.Id, false, null, null, null, null, SourceNone);
    }

    private static ResolvedFeePlanDto Map(int classId, FeePlan plan, string source) =>
        new(classId, true, plan.Id, plan.Amount, plan.Currency, plan.Title, source);
}

internal static class FeePlanMapper
{
    public static FeePlanDto ToDto(FeePlan plan) =>
        new(
            plan.Id,
            plan.CourseId,
            plan.Course?.Name,
            plan.ClassId,
            plan.Class?.Title,
            plan.TermId,
            plan.Term?.Name,
            plan.Title,
            plan.Amount,
            plan.Currency,
            plan.ClassId is > 0 ? "Class" : "Course");

    public static async Task<FeePlanDto> LoadAsync(IAppDbContext db, int id, CancellationToken cancellationToken)
    {
        var plan = await db.FeePlans
            .Include(p => p.Course)
            .Include(p => p.Class)
            .Include(p => p.Term)
            .FirstAsync(p => p.Id == id, cancellationToken);
        return ToDto(plan);
    }
}
