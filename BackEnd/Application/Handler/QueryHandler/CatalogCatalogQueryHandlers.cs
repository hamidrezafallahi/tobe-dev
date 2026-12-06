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

public class GetProgramsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetProgramsQuery, ServiceResult<List<ProgramDto>>>
{
    public async Task<ServiceResult<List<ProgramDto>>> Handle(
        GetProgramsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.AcademicPrograms
            .Include(p => p.Courses)
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<ProgramDto>>.Ok(items.Select(CatalogMap.ToDto).ToList());
    }
}

public class GetProgramByIdQueryHandler(IUnitOfWork db)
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

public class GetCoursesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCoursesQuery, ServiceResult<List<CourseDto>>>
{
    public async Task<ServiceResult<List<CourseDto>>> Handle(
        GetCoursesQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Courses.Include(c => c.Program).AsQueryable();
        if (request.ProgramId is int programId)
            query = query.Where(c => c.ProgramId == programId);

        var items = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<CourseDto>>.Ok(items.Select(CatalogMap.ToDto).ToList());
    }
}

public class GetCourseByIdQueryHandler(IUnitOfWork db)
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

public class GetCefrLevelsQueryHandler : IRequestHandler<GetCefrLevelsQuery, ServiceResult<List<string>>>
{
    public Task<ServiceResult<List<string>>> Handle(GetCefrLevelsQuery request, CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<List<string>>.Ok(CefrLevels.Codes.ToList()));
}


