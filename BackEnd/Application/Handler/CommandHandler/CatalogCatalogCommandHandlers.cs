using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Catalog;

public class CreateProgramCommandValidator : AbstractValidator<CreateProgramCommand>
{
    public CreateProgramCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public class CreateProgramCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateProgramCommand, ServiceResult<ProgramDto>>
{
    public async Task<ServiceResult<ProgramDto>> Handle(
        CreateProgramCommand request,
        CancellationToken cancellationToken)
    {
        AcademicProgram program;
        try
        {
            program = AcademicProgram.Create(
                request.Name, request.Code, request.Description, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ProgramDto>.Failed(ex.Message);
        }

        if (await db.AcademicPrograms.AnyAsync(p => !p.IsDeleted && p.Code == program.Code, cancellationToken))
            return ServiceResult<ProgramDto>.Conflict("Program code already exists.");
        if (await db.AcademicPrograms.AnyAsync(p => !p.IsDeleted && p.Name == program.Name, cancellationToken))
            return ServiceResult<ProgramDto>.Conflict("Program name already exists.");

        db.AcademicPrograms.Add(program);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ProgramDto>.Ok(CatalogMap.ToDto(program));
    }
}

public class UpdateProgramCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateProgramCommand, ServiceResult<ProgramDto>>
{
    public async Task<ServiceResult<ProgramDto>> Handle(
        UpdateProgramCommand request,
        CancellationToken cancellationToken)
    {
        var query = db.AcademicPrograms.AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(p => p.Courses);
        var program = await query.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (program is null)
            return ServiceResult<ProgramDto>.NotFound("Program not found.");

        try
        {
            program.Update(request.Name, request.Code, request.Description, request.IsActive, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ProgramDto>.Failed(ex.Message);
        }

        if (await db.AcademicPrograms.AnyAsync(p => !p.IsDeleted && p.Code == program.Code && p.Id != program.Id, cancellationToken))
            return ServiceResult<ProgramDto>.Conflict("Program code already exists.");
        if (await db.AcademicPrograms.AnyAsync(p => !p.IsDeleted && p.Name == program.Name && p.Id != program.Id, cancellationToken))
            return ServiceResult<ProgramDto>.Conflict("Program name already exists.");

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ProgramDto>.Ok(CatalogMap.ToDto(program));
    }
}

public class DeleteProgramCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<DeleteProgramCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteProgramCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var query = db.AcademicPrograms.AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(p => p.Courses);
        var program = await query.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (program is null)
            return ServiceResult<object>.NotFound("Program not found.");
        if (program.Courses.Any(c => !c.IsDeleted))
            return ServiceResult<object>.Failed("Cannot delete a program that has courses. Delete its courses first.");
        if (await db.CourseClasses.AnyAsync(c => c.ProgramId == program.Id && !c.IsDeleted, cancellationToken))
            return ServiceResult<object>.Failed("Cannot delete a program that has classes.");

        if (await db.FeePlans.AnyAsync(p => p.ProgramId == program.Id, cancellationToken))
            return ServiceResult<object>.Conflict("Cannot delete a program that has fee plans.");
        if (await db.GrammarLessons.AnyAsync(l => l.RelatedProgramId == program.Id, cancellationToken))
            return ServiceResult<object>.Conflict("Cannot delete a program that has related grammar lessons.");
        program.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class CreateCourseCommandValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseCommandValidator()
    {
        RuleFor(x => x.ProgramId).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LevelCode).NotEmpty().MaximumLength(50)
            .Must(CefrLevels.IsValid)
            .WithMessage($"Level must be one of: {string.Join(", ", CefrLevels.Codes)}.");
        RuleFor(x => x.DefaultCapacity).InclusiveBetween(1, 10);
        RuleFor(x => x.DefaultDurationMinutes).InclusiveBetween(15, 240);
        RuleFor(x => x.DefaultSessionCount).GreaterThan(0).When(x => x.DefaultSessionCount.HasValue);
        RuleFor(x => x.SyllabusSummary).MaximumLength(2000);
    }
}

public class CreateCourseCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        CreateCourseCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink) return ServiceResult<CourseDto>.Conflict("Course catalog is retired.");
        var program = await db.AcademicPrograms.FirstOrDefaultAsync(p => p.Id == request.ProgramId, cancellationToken);
        if (program is null)
            return ServiceResult<CourseDto>.Failed("Program not found.");
        if (!program.IsActive)
            return ServiceResult<CourseDto>.Failed("Cannot add a course to an inactive program.");

        Course course;
        try
        {
            course = Course.Create(
                request.ProgramId,
                request.Name,
                request.LevelCode,
                request.DefaultCapacity,
                request.DefaultSessionCount,
                request.DefaultDurationMinutes,
                request.SyllabusSummary,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseDto>.Failed(ex.Message);
        }

        if (await db.Courses.AnyAsync(
                c => !c.IsDeleted && c.ProgramId == course.ProgramId && c.Name == course.Name, cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course name already exists in this program.");

        db.Courses.Add(course);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CourseDto>.Ok(new CourseDto(
            course.Id,
            course.ProgramId,
            program.Name,
            program.Code,
            course.Name,
            course.LevelCode,
            course.DefaultCapacity,
            course.DefaultSessionCount,
            course.DefaultDurationMinutes,
            course.SyllabusSummary,
            course.IsActive));
    }
}

public class UpdateCourseCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        UpdateCourseCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink) return ServiceResult<CourseDto>.Conflict("Course catalog is retired.");
        var course = await db.Courses.Include(c => c.Program)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (course is null)
            return ServiceResult<CourseDto>.NotFound("Course not found.");

        try
        {
            course.Update(
                request.Name,
                request.LevelCode,
                request.DefaultCapacity,
                request.DefaultSessionCount,
                request.DefaultDurationMinutes,
                request.SyllabusSummary,
                request.IsActive,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseDto>.Failed(ex.Message);
        }

        if (await db.Courses.AnyAsync(
                c => !c.IsDeleted && c.ProgramId == course.ProgramId && c.Name == course.Name && c.Id != course.Id,
                cancellationToken))
            return ServiceResult<CourseDto>.Conflict("Course name already exists in this program.");

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<CourseDto>.Ok(CatalogMap.ToDto(course));
    }
}

public class DeleteCourseCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteCourseCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteCourseCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink) return ServiceResult<object>.Conflict("Course catalog is retired.");
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (course is null)
            return ServiceResult<object>.NotFound("Course not found.");
        if (await db.CourseClasses.AnyAsync(c => c.CourseId == course.Id, cancellationToken))
            return ServiceResult<object>.Failed("Cannot delete a course that has classes.");

        course.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}


