using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

public class GetMyNotificationPreferencesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetMyNotificationPreferencesQuery, ServiceResult<List<NotificationPreferenceDto>>>
{
    public async Task<ServiceResult<List<NotificationPreferenceDto>>> Handle(
        GetMyNotificationPreferencesQuery request,
        CancellationToken cancellationToken)
    {
        var role = await db.Users.Where(u => u.Id == request.UserId)
            .Select(u => u.Role.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (role is null)
            return ServiceResult<List<NotificationPreferenceDto>>.NotFound("User not found.");

        return ServiceResult<List<NotificationPreferenceDto>>.Ok(
            await NotificationPreferences.ForUserAsync(db, request.UserId, role, cancellationToken));
    }
}
