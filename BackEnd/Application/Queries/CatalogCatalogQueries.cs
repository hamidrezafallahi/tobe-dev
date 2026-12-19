using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Catalog;

public record GetCoursesQuery : IRequest<ServiceResult<List<CourseDto>>>;

public record GetCourseByIdQuery(int Id) : IRequest<ServiceResult<CourseDto>>;

public record GetCefrLevelsQuery : IRequest<ServiceResult<List<string>>>;
