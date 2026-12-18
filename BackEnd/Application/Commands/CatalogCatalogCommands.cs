using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Catalog;

public record CreateCourseCommand(
    string Name,
    string Code,
    string? Description,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

public record UpdateCourseCommand(
    int Id,
    string Name,
    string Code,
    string? Description,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<CourseDto>>;

public record DeleteCourseCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;
