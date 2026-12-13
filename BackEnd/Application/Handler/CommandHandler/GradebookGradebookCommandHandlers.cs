using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Gradebook;

public class UpsertGradebookWeightsCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpsertGradebookWeightsCommand, ServiceResult<GradebookWeightsDto>>
{
    public async Task<ServiceResult<GradebookWeightsDto>> Handle(
        UpsertGradebookWeightsCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink && request.CourseId.HasValue)
            return ServiceResult<GradebookWeightsDto>.Conflict("Historical course weights are immutable. Use a Class.");
        var hasClass = request.ClassId is > 0;
        var hasCourse = request.CourseId is > 0;
        if (hasClass == hasCourse)
            return ServiceResult<GradebookWeightsDto>.Failed("Provide either classId or courseId.");

        try
        {
            GradebookWeightPolicy.EnsureValid(
                request.AttendancePercent,
                request.HomeworkPercent,
                request.QuizzesPercent);
        }
        catch (DomainException ex)
        {
            return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
        }

        if (hasClass)
        {
            var courseClass = await db.CourseClasses
                .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
            if (courseClass is null)
                return ServiceResult<GradebookWeightsDto>.NotFound("Class not found.");

            var manageError = await GradebookAuth.CanViewAsync(
                db, courseClass, request.CurrentUserId, cancellationToken);
            if (manageError is not null)
                return ServiceResult<GradebookWeightsDto>.Forbidden(manageError);

            var existing = await db.GradebookWeightPolicies
                .FirstOrDefaultAsync(p => p.ClassId == request.ClassId, cancellationToken);
            try
            {
                if (existing is null)
                {
                    existing = GradebookWeightPolicy.ForClass(
                        request.ClassId!.Value,
                        request.AttendancePercent,
                        request.HomeworkPercent,
                        request.QuizzesPercent,
                        request.CurrentUserId);
                    db.GradebookWeightPolicies.Add(existing);
                }
                else
                {
                    existing.Update(
                        request.AttendancePercent,
                        request.HomeworkPercent,
                        request.QuizzesPercent,
                        request.CurrentUserId);
                }
            }
            catch (DomainException ex)
            {
                return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
            }

            await db.SaveChangesAsync(cancellationToken);
            return ServiceResult<GradebookWeightsDto>.Ok(new GradebookWeightsDto(
                existing.AttendancePercent,
                existing.HomeworkPercent,
                existing.QuizzesPercent,
                GradebookWeightResolver.SourceClass));
        }

        var courseAuth = await GradebookAuth.CanManageCoursePolicyAsync(
            db, request.CurrentUserId, cancellationToken);
        if (courseAuth is not null)
            return ServiceResult<GradebookWeightsDto>.Forbidden(courseAuth);

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);
        if (course is null)
            return ServiceResult<GradebookWeightsDto>.NotFound("Course not found.");

        var courseRow = await db.GradebookWeightPolicies
            .FirstOrDefaultAsync(p => p.CourseId == request.CourseId, cancellationToken);
        try
        {
            if (courseRow is null)
            {
                courseRow = GradebookWeightPolicy.ForCourse(
                    request.CourseId!.Value,
                    request.AttendancePercent,
                    request.HomeworkPercent,
                    request.QuizzesPercent,
                    request.CurrentUserId);
                db.GradebookWeightPolicies.Add(courseRow);
            }
            else
            {
                courseRow.Update(
                    request.AttendancePercent,
                    request.HomeworkPercent,
                    request.QuizzesPercent,
                    request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<GradebookWeightsDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<GradebookWeightsDto>.Ok(new GradebookWeightsDto(
            courseRow.AttendancePercent,
            courseRow.HomeworkPercent,
            courseRow.QuizzesPercent,
            GradebookWeightResolver.SourceCourse));
    }
}


