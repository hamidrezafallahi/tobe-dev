using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

public class SetMyNotificationPreferenceCommandHandler(IUnitOfWork db)
    : IRequestHandler<SetMyNotificationPreferenceCommand, ServiceResult<List<NotificationPreferenceDto>>>
{
    public async Task<ServiceResult<List<NotificationPreferenceDto>>> Handle(
        SetMyNotificationPreferenceCommand request,
        CancellationToken cancellationToken)
    {
        var role = await db.Users.Where(u => u.Id == request.UserId)
            .Select(u => u.Role.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (role is null)
            return ServiceResult<List<NotificationPreferenceDto>>.NotFound("User not found.");

        // Enum.TryParse alone would also accept "7".
        if (!Enum.TryParse<NotificationCategory>(request.Category, ignoreCase: true, out var category)
            || int.TryParse(request.Category, out _)
            || !NotificationCategories.ForRole(role).Contains(category))
            return ServiceResult<List<NotificationPreferenceDto>>.Failed("Notification category is invalid.");

        var saved = await db.NotificationPreferences
            .FirstOrDefaultAsync(p => p.UserId == request.UserId && p.Category == category, cancellationToken);
        if (saved is null)
            db.NotificationPreferences.Add(NotificationPreference.Create(request.UserId, category, request.PushEnabled));
        else
            saved.SetPushEnabled(request.PushEnabled);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<List<NotificationPreferenceDto>>.Ok(
            await NotificationPreferences.ForUserAsync(db, request.UserId, role, cancellationToken));
    }
}
