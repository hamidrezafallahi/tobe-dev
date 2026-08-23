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

public record GetProgramsQuery : IRequest<ServiceResult<List<ProgramDto>>>;

public class GetProgramsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetProgramsQuery, ServiceResult<List<ProgramDto>>>
{
    public async Task<ServiceResult<List<ProgramDto>>> Handle(
        GetProgramsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.AcademicPrograms
            .Include(p => p.Courses)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<ProgramDto>>.Ok(items.Select(CatalogMap.ToDto).ToList());
    }
}

public record GetProgramByIdQuery(int Id) : IRequest<ServiceResult<ProgramDto>>;

public class GetProgramByIdQueryHandler(IAppDbContext db)
    : IRequestHandler<GetProgramByIdQuery, ServiceResult<ProgramDto>>
{
    public async Task<ServiceResult<ProgramDto>> Handle(
        GetProgramByIdQuery request,
        CancellationToken cancellationToken)
    {
        var program = await db.AcademicPrograms
            .Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (program is null)
            return ServiceResult<ProgramDto>.NotFound("Program not found.");
        return ServiceResult<ProgramDto>.Ok(CatalogMap.ToDto(program));
    }
}

public record CreateProgramCommand(string Name, string Code, string? Description, int? CurrentUserId)
    : IRequest<ServiceResult<ProgramDto>>;

public class CreateProgramCommandValidator : AbstractValidator<CreateProgramCommand>
{
    public CreateProgramCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public class CreateProgramCommandHandler(IAppDbContext db)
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

public record UpdateProgramCommand(
    int Id,
    string Name,
    string Code,
    string? Description,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<ProgramDto>>;

public class UpdateProgramCommandHandler(IAppDbContext db)
    : IRequestHandler<UpdateProgramCommand, ServiceResult<ProgramDto>>
{
    public async Task<ServiceResult<ProgramDto>> Handle(
        UpdateProgramCommand request,
        CancellationToken cancellationToken)
    {
        var program = await db.AcademicPrograms
            .Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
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

public record DeleteProgramCommand(int Id, int? CurrentUserId)
    : IRequest<ServiceResult<object>>;

public class DeleteProgramCommandHandler(IAppDbContext db)
    : IRequestHandler<DeleteProgramCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteProgramCommand request,
        CancellationToken cancellationToken)
    {
        var program = await db.AcademicPrograms
            .Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (program is null)
            return ServiceResult<object>.NotFound("Program not found.");
        if (program.Courses.Any(c => !c.IsDeleted))
            return ServiceResult<object>.Failed("Cannot delete a program that has courses. Delete its courses first.");

        program.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public record GetCoursesQuery(int? ProgramId) : IRequest<ServiceResult<List<CourseDto>>>;

public class GetCoursesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetCoursesQuery, ServiceResult<List<CourseDto>>>
{
    public async Task<ServiceResult<List<CourseDto>>> Handle(
        GetCoursesQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Courses.Include(c => c.Program).AsQueryable();
        if (request.ProgramId is int programId)
            query = query.Where(c => c.ProgramId == programId);

        var items = await query.OrderBy(c => c.Program.Name).ThenBy(c => c.LevelCode).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<CourseDto>>.Ok(items.Select(CatalogMap.ToDto).ToList());
    }
}

public record GetCourseByIdQuery(int Id) : IRequest<ServiceResult<CourseDto>>;

public class GetCourseByIdQueryHandler(IAppDbContext db)
    : IRequestHandler<GetCourseByIdQuery, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        GetCourseByIdQuery request,
        CancellationToken cancellationToken)
    {
        var course = await db.Courses.Include(c => c.Program)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (course is null)
            return ServiceResult<CourseDto>.NotFound("Course not found.");
        return ServiceResult<CourseDto>.Ok(CatalogMap.ToDto(course));
    }
}

public record CreateCourseCommand(
    int ProgramId,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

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

public class CreateCourseCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        CreateCourseCommand request,
        CancellationToken cancellationToken)
    {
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

public record UpdateCourseCommand(
    int Id,
    string Name,
    string LevelCode,
    int DefaultCapacity,
    int? DefaultSessionCount,
    int DefaultDurationMinutes,
    string? SyllabusSummary,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

public class UpdateCourseCommandHandler(IAppDbContext db)
    : IRequestHandler<UpdateCourseCommand, ServiceResult<CourseDto>>
{
    public async Task<ServiceResult<CourseDto>> Handle(
        UpdateCourseCommand request,
        CancellationToken cancellationToken)
    {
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

public record DeleteCourseCommand(int Id, int? CurrentUserId)
    : IRequest<ServiceResult<object>>;

public class DeleteCourseCommandHandler(IAppDbContext db)
    : IRequestHandler<DeleteCourseCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteCourseCommand request,
        CancellationToken cancellationToken)
    {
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

public record GetCefrLevelsQuery : IRequest<ServiceResult<List<string>>>;

public class GetCefrLevelsQueryHandler : IRequestHandler<GetCefrLevelsQuery, ServiceResult<List<string>>>
{
    public Task<ServiceResult<List<string>>> Handle(GetCefrLevelsQuery request, CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<List<string>>.Ok(CefrLevels.Codes.ToList()));
}

internal static class CatalogMap
{
    public static ProgramDto ToDto(AcademicProgram p) => new(
        p.Id,
        p.Name,
        p.Code,
        p.Description,
        p.IsActive,
        p.Courses?.Count(c => !c.IsDeleted) ?? 0);

    public static CourseDto ToDto(Course c) => new(
        c.Id,
        c.ProgramId,
        c.Program?.Name ?? string.Empty,
        c.Program?.Code ?? string.Empty,
        c.Name,
        c.LevelCode,
        c.DefaultCapacity,
        c.DefaultSessionCount,
        c.DefaultDurationMinutes,
        c.SyllabusSummary,
        c.IsActive);
}
