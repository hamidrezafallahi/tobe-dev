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
        var hasClass = request.ClassId is > 0;
        var hasCourse = request.CourseId is > 0;
        if (hasClass == hasCourse)
            return ServiceResult<FeePlanDto>.Failed("Provide exactly one of classId or courseId.");
        if (request.TermId is <= 0)
            return ServiceResult<FeePlanDto>.Failed("Term is invalid.");

        await using var tx = await writes.BeginAsync(cancellationToken);
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (actor is null || !RoleNames.HasStaffAccess(actor.Role.Name))
            return ServiceResult<FeePlanDto>.Forbidden("Only active staff can manage fee plans.");

        try
        {
            FeePlan plan;
            if (hasClass)
            {
                var cls = await db.Classes.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
                if (cls is null) return ServiceResult<FeePlanDto>.NotFound("Class not found.");
                if (request.TermId.HasValue && request.TermId != cls.TermId)
                    return ServiceResult<FeePlanDto>.Failed("Term must match the class term.");
                if (request.TermId.HasValue && !await db.AcademicTerms.AnyAsync(t => t.Id == request.TermId, cancellationToken))
                    return ServiceResult<FeePlanDto>.NotFound("Term not found.");

                plan = await db.FeePlans.FirstOrDefaultAsync(p => p.ClassId == cls.Id, cancellationToken)
                    ?? FeePlan.ForClass(cls.Id, request.Title, request.Amount, cls.TermId,
                        request.Currency, request.CurrentUserId);
                if (plan.Id == 0) db.FeePlans.Add(plan);
                else plan.Update(request.Title, request.Amount, request.Currency, request.CurrentUserId);
            }
            else
            {
                if (!await db.Courses.AnyAsync(c => c.Id == request.CourseId, cancellationToken))
                    return ServiceResult<FeePlanDto>.NotFound("Course not found.");
                if (request.TermId.HasValue && !await db.AcademicTerms.AnyAsync(t => t.Id == request.TermId, cancellationToken))
                    return ServiceResult<FeePlanDto>.NotFound("Term not found.");

                plan = await db.FeePlans.FirstOrDefaultAsync(
                    p => p.CourseId == request.CourseId && p.TermId == request.TermId, cancellationToken)
                    ?? FeePlan.ForCourse(request.CourseId!.Value, request.Title, request.Amount,
                        request.TermId, request.Currency, request.CurrentUserId);
                if (plan.Id == 0) db.FeePlans.Add(plan);
                else plan.Update(request.Title, request.Amount, request.Currency, request.CurrentUserId);
            }

            await db.SaveChangesAsync(cancellationToken);
            var result = await FeePlanMapper.LoadAsync(db, plan.Id, cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return ServiceResult<FeePlanDto>.Ok(result);
        }
        catch (DomainException ex)
        {
            return ServiceResult<FeePlanDto>.Failed(ex.Message);
        }
    }
}
