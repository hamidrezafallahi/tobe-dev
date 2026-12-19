using Common;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.PublicSite;

public sealed class PlacementClassSelectionHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementClassSelection, ServiceResult<PlacementClassSelectionDto>>
{
    public async Task<ServiceResult<PlacementClassSelectionDto>> Handle(GetPlacementClassSelection request, CancellationToken ct)
    {
        var result = await PublicCourseCatalog.OpenClasses(db, DateOnly.FromDateTime(DateTime.UtcNow))
            .Where(c => c.Id == request.ClassId && c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active) < c.Capacity)
            .Select(c => new PlacementClassSelectionDto(c.Id, c.Title, c.Level, c.Term.Name, c.CourseId,
                c.Course.Name, c.DeliveryMode.ToString(), c.Format.ToString(),
                Math.Max(0, c.Capacity - c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active))))
            .FirstOrDefaultAsync(ct);
        return result == null ? ServiceResult<PlacementClassSelectionDto>.NotFound("Public class not found.")
            : ServiceResult<PlacementClassSelectionDto>.Ok(result);
    }
}
