using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Catalog;

public class CreateCourseCommandValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Course.NameMaxLength);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(Course.CodeMaxLength);
        RuleFor(x => x.Description).MaximumLength(Course.DescriptionMaxLength);
    }
}

public class CreateCourseCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        CreateCourseCommand request,
        CancellationToken cancellationToken)
    {
        Course course;
        try
        {
            course = Course.Create(request.Name, request.Code, request.Description, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseDto>.Failed(ex.Message);
        }

        if (await db.Courses.AnyAsync(c => !c.IsDeleted && c.Code == course.Code, cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course code already exists.");
        if (await db.Courses.AnyAsync(c => !c.IsDeleted && c.Name == course.Name, cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course name already exists.");

        db.Courses.Add(course);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CourseDto>.Ok(CatalogMap.ToDto(course));
    }
}

public class UpdateCourseCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        UpdateCourseCommand request,
        CancellationToken cancellationToken)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (course is null) return ServiceResult<CourseDto>.NotFound("Course not found.");

        try
        {
            course.Update(request.Name, request.Code, request.Description, request.IsActive, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseDto>.Failed(ex.Message);
        }

        if (await db.Courses.AnyAsync(c => !c.IsDeleted && c.Code == course.Code && c.Id != course.Id, cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course code already exists.");
        if (await db.Courses.AnyAsync(c => !c.IsDeleted && c.Name == course.Name && c.Id != course.Id, cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course name already exists.");

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CourseDto>.Ok(CatalogMap.ToDto(course));
    }
}

public class DeleteCourseCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<DeleteCourseCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteCourseCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var course = await db.Courses.Include(c => c.Classes)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (course is null) return ServiceResult<object>.NotFound("Course not found.");
        if (course.Classes.Any(c => !c.IsDeleted))
            return ServiceResult<object>.Failed("Cannot delete a course that has classes.");
        if (await db.FeePlans.AnyAsync(p => p.CourseId == course.Id, cancellationToken))
            return ServiceResult<object>.Conflict("Cannot delete a course that has fee plans.");
        if (await db.GrammarLessons.AnyAsync(l => l.RelatedCourseId == course.Id, cancellationToken))
            return ServiceResult<object>.Conflict("Cannot delete a course that has related grammar lessons.");

        course.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}
