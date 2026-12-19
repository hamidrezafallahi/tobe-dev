using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

internal static class FeePlanResolver
{
    public const string SourceNone = "None";
    public const string SourceClass = "Class";
    public const string SourceCourseTerm = "CourseTerm";
    public const string SourceCourse = "Course";

    public static async Task<ResolvedFeePlanDto> ResolveAsync(
        IUnitOfWork db,
        Class courseClass,
        CancellationToken cancellationToken)
    {
        var plans = await db.FeePlans.AsNoTracking()
            .Where(p => p.IsActive && (p.ClassId == courseClass.Id || p.CourseId == courseClass.CourseId))
            .ToListAsync(cancellationToken);
        return Resolve(courseClass, plans);
    }

    internal static ResolvedFeePlanDto Resolve(Class courseClass, IEnumerable<FeePlan> plans)
    {
        var active = plans.Where(p => p.IsActive && !p.IsDeleted).ToArray();
        var plan = active.FirstOrDefault(p => p.ClassId == courseClass.Id);
        if (plan != null) return Map(courseClass.Id, plan, SourceClass);
        plan = active.FirstOrDefault(p => p.CourseId == courseClass.CourseId && p.TermId == courseClass.TermId);
        if (plan != null) return Map(courseClass.Id, plan, SourceCourseTerm);
        plan = active.FirstOrDefault(p => p.CourseId == courseClass.CourseId && p.TermId == null);
        return plan == null ? new ResolvedFeePlanDto(courseClass.Id, false, null, null, null, null, SourceNone)
            : Map(courseClass.Id, plan, SourceCourse);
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
            plan.ClassId is > 0 ? FeePlanResolver.SourceClass
                : FeePlanResolver.SourceCourse);

    public static async Task<FeePlanDto> LoadAsync(IUnitOfWork db, int id, CancellationToken cancellationToken)
    {
        var plan = await db.FeePlans
            .Include(p => p.Course)
            .Include(p => p.Class)
            .Include(p => p.Term)
            .FirstAsync(p => p.Id == id, cancellationToken);
        return ToDto(plan);
    }
}
