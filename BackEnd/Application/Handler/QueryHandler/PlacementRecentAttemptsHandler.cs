using Common;
using LanguageInstitute.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Placement;

/// <summary>Staff admit screen: latest completed placement attempts with the student's name.</summary>
public record GetRecentPlacementAttemptsQuery(int Take) : IRequest<ServiceResult<List<RecentPlacementAttemptDto>>>;

public record RecentPlacementAttemptDto(
    int AttemptId,
    int StudentUserId,
    string StudentName,
    string StudentEmail,
    string? StudentPhone,
    string? RecommendedLevel,
    int? RawScore,
    int? TotalQuestions,
    DateTime CompletedAt);

public class GetRecentPlacementAttemptsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetRecentPlacementAttemptsQuery, ServiceResult<List<RecentPlacementAttemptDto>>>
{
    public async Task<ServiceResult<List<RecentPlacementAttemptDto>>> Handle(GetRecentPlacementAttemptsQuery request, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(request.Take, 1, 50);
        var items = await db.PlacementAttempts.AsNoTracking()
            .Where(a => a.CompletedAt != null)
            .OrderByDescending(a => a.CompletedAt)
            .Take(take)
            .Select(a => new RecentPlacementAttemptDto(
                a.Id,
                a.UserId,
                (a.User.FirstName + " " + a.User.LastName),
                a.User.Email ?? "",
                a.User.Phone,
                a.RecommendedLevel,
                a.RawScore,
                a.TotalQuestions,
                a.CompletedAt!.Value))
            .ToListAsync(cancellationToken);
        return ServiceResult<List<RecentPlacementAttemptDto>>.Ok(items);
    }
}
