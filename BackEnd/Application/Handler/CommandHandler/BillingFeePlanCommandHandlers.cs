using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public class UpsertFeePlanCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<UpsertFeePlanCommand, ServiceResult<FeePlanDto>>
{
    public async Task<ServiceResult<FeePlanDto>> Handle(
        UpsertFeePlanCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink && request.CourseId.HasValue)
            return ServiceResult<FeePlanDto>.Conflict("Historical course fees are immutable. Use a Program or Class.");
        var hasClass = request.ClassId is > 0;
        var hasCourse = request.CourseId is > 0;
        var hasProgram = request.ProgramId is > 0;
        if ((hasClass ? 1 : 0) + (hasCourse ? 1 : 0) + (hasProgram ? 1 : 0) != 1
            || request.ClassId is <= 0 || request.CourseId is <= 0 || request.ProgramId is <= 0)
            return ServiceResult<FeePlanDto>.Failed("Provide exactly one classId, courseId or programId.");
        if (request.TermId is <= 0)
            return ServiceResult<FeePlanDto>.Failed("Term is invalid.");

        // Serialize catalog/plan writes and the read-before-insert upsert, also across API processes.
        await using var tx = await writes.BeginAsync(cancellationToken);
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (actor is null || !RoleNames.HasStaffAccess(actor.Role.Name))
            return ServiceResult<FeePlanDto>.Forbidden("Only active staff can manage fee plans.");

        if (hasProgram)
        {
            if (!await db.AcademicPrograms.AnyAsync(p => p.Id == request.ProgramId, cancellationToken))
                return ServiceResult<FeePlanDto>.NotFound("Program not found.");
            if (request.TermId.HasValue && !await db.AcademicTerms.AnyAsync(t => t.Id == request.TermId, cancellationToken))
                return ServiceResult<FeePlanDto>.NotFound("Term not found.");

            var plan = await db.FeePlans.FirstOrDefaultAsync(
                p => p.ProgramId == request.ProgramId && p.TermId == request.TermId, cancellationToken);
            try
            {
                if (plan is null)
                {
                    plan = FeePlan.ForProgram(request.ProgramId!.Value, request.Title, request.Amount,
                        request.TermId, request.Currency, request.CurrentUserId);
                    db.FeePlans.Add(plan);
                }
                else
                    plan.Update(request.Title, request.Amount, request.Currency, request.CurrentUserId);
            }
            catch (DomainException ex)
            {
                return ServiceResult<FeePlanDto>.Failed(ex.Message);
            }

            await db.SaveChangesAsync(cancellationToken);
            var result = await FeePlanMapper.LoadAsync(db, plan.Id, cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ServiceResult<FeePlanDto>.Ok(result);
        }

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
            var result = await FeePlanMapper.LoadAsync(db, existing.Id, cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ServiceResult<FeePlanDto>.Ok(result);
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
        var courseResult = await FeePlanMapper.LoadAsync(db, courseRow.Id, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<FeePlanDto>.Ok(courseResult);
    }
}


