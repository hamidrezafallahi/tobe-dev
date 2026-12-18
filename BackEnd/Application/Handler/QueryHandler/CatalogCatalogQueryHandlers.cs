using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Catalog;

public class GetCoursesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCoursesQuery, ServiceResult<List<CourseDto>>>
{
    public async Task<ServiceResult<List<CourseDto>>> Handle(
        GetCoursesQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.Courses
            .Include(c => c.Classes)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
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
        var course = await db.Courses.Include(c => c.Classes)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        return course is null
            ? ServiceResult<CourseDto>.NotFound("Course not found.")
            : ServiceResult<CourseDto>.Ok(CatalogMap.ToDto(course));
    }
}

public class GetCefrLevelsQueryHandler : IRequestHandler<GetCefrLevelsQuery, ServiceResult<List<string>>>
{
    public Task<ServiceResult<List<string>>> Handle(GetCefrLevelsQuery request, CancellationToken cancellationToken)
        => Task.FromResult(ServiceResult<List<string>>.Ok(CefrLevels.Codes.ToList()));
}
