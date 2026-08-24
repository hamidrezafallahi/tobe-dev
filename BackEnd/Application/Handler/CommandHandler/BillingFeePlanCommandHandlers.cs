using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public class UpsertFeePlanCommandHandler(IUnitOfWork db)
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


