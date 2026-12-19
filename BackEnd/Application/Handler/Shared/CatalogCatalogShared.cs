using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Features.Catalog;

internal static class CatalogMap
{
    public static CourseDto ToDto(Course course) => new(
        course.Id,
        course.Name,
        course.Code,
        course.Description,
        course.IsActive,
        course.Classes.Count(c => !c.IsDeleted));
}
