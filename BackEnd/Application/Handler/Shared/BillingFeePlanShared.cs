using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

internal static class FeePlanResolver
{
    public const string SourceNone = "None";
    public const string SourceClass = "Class";
    public const string SourceCourseTerm = "CourseTerm";
    public const string SourceCourse = "Course";
    public const string SourceProgramTerm = "ProgramTerm";
    public const string SourceProgram = "Program";

    public static async Task<ResolvedFeePlanDto> ResolveAsync(
        IUnitOfWork db,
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

        // During transition do not let a new program tariff silently price a legacy
        // course-linked class, even if its previous course had no fee. PC-03 migration
        // must explicitly preserve its effective tariff before retiring that link.
        if (courseClass.CourseId is null && courseClass.ProgramId is int programId)
        {
            var termPlan = await db.FeePlans.FirstOrDefaultAsync(
                p => p.ProgramId == programId && p.TermId == courseClass.TermId, cancellationToken);
            if (termPlan is not null)
                return Map(courseClass.Id, termPlan, SourceProgramTerm);
            var programDefault = await db.FeePlans.FirstOrDefaultAsync(
                p => p.ProgramId == programId && p.TermId == null, cancellationToken);
            if (programDefault is not null)
                return Map(courseClass.Id, programDefault, SourceProgram);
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
            plan.ClassId is > 0 ? "Class" : plan.ProgramId is > 0 ? "Program" : plan.ArchivedCourseId.HasValue ? "ArchivedCourse" : "Course",
            plan.ProgramId,
            plan.Program?.Name,
            plan.ArchivedCourseId);

    public static async Task<FeePlanDto> LoadAsync(IUnitOfWork db, int id, CancellationToken cancellationToken)
    {
        var query = db.FeePlans.Include(p => p.Program).Include(p => p.Class).Include(p => p.Term).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(p => p.Course);
        var plan = await query.FirstAsync(p => p.Id == id, cancellationToken);
        return ToDto(plan);
    }
}


