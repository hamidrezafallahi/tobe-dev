using System.Text.Json;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Common.Settings;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Notifications;

public class MarkNotificationReadCommandHandler(IUnitOfWork db)
    : IRequestHandler<MarkNotificationReadCommand, ServiceResult<InAppNotificationDto>>
{
    public async Task<ServiceResult<InAppNotificationDto>> Handle(
        MarkNotificationReadCommand request,
        CancellationToken cancellationToken)
    {
        var notification = await db.InAppNotifications
            .FirstOrDefaultAsync(n => n.Id == request.NotificationId && n.UserId == request.UserId,
                cancellationToken);
        if (notification is null)
            return ServiceResult<InAppNotificationDto>.NotFound("Notification not found.");

        notification.MarkRead(request.UserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<InAppNotificationDto>.Ok(NotificationMap.Map(notification));
    }
}

public class MarkAllNotificationsReadCommandHandler(IUnitOfWork db)
    : IRequestHandler<MarkAllNotificationsReadCommand, ServiceResult<NotificationUnreadCountDto>>
{
    public async Task<ServiceResult<NotificationUnreadCountDto>> Handle(
        MarkAllNotificationsReadCommand request,
        CancellationToken cancellationToken)
    {
        var unread = await db.InAppNotifications
            .Where(n => n.UserId == request.UserId && n.ReadAt == null)
            .ToListAsync(cancellationToken);
        foreach (var item in unread)
            item.MarkRead(request.UserId);
        if (unread.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<NotificationUnreadCountDto>.Ok(new NotificationUnreadCountDto(unread.Count));
    }
}


