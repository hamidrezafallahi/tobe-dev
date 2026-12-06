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

public class GetMyNotificationsQueryHandler(
    IUnitOfWork db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions)
    : IRequestHandler<GetMyNotificationsQuery, ServiceResult<InAppNotificationSummaryDto>>
{
    public async Task<ServiceResult<InAppNotificationSummaryDto>> Handle(
        GetMyNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<InAppNotificationSummaryDto>.NotFound("User not found.");

        await NotificationSync.EnsureSessionSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureAssignmentDueSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureInvoiceDebtReminderAsync(db, user, cancellationToken);
        await NotificationEmailSync.EnsureSessionSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureAssignmentDueSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureInvoiceDebtReminderEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);

        var items = await db.InAppNotifications
            .Where(n => n.UserId == request.UserId)
            .OrderByDescending(n => n.SentAt).ThenByDescending(n => n.Id)
            .Take(50)
            .Select(n => new InAppNotificationDto(
                n.Id,
                n.TemplateKey,
                n.Title,
                n.Body,
                n.PayloadJson,
                n.RelatedEntityType,
                n.RelatedEntityId,
                n.SentAt,
                n.ReadAt,
                n.ReadAt != null))
            .ToListAsync(cancellationToken);

        var unread = await db.InAppNotifications
            .CountAsync(n => n.UserId == request.UserId && n.ReadAt == null, cancellationToken);

        return ServiceResult<InAppNotificationSummaryDto>.Ok(new InAppNotificationSummaryDto(items, unread));
    }
}

public class GetUnreadNotificationCountQueryHandler(
    IUnitOfWork db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions)
    : IRequestHandler<GetUnreadNotificationCountQuery, ServiceResult<NotificationUnreadCountDto>>
{
    public async Task<ServiceResult<NotificationUnreadCountDto>> Handle(
        GetUnreadNotificationCountQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<NotificationUnreadCountDto>.NotFound("User not found.");

        await NotificationSync.EnsureSessionSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureAssignmentDueSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureInvoiceDebtReminderAsync(db, user, cancellationToken);
        await NotificationEmailSync.EnsureSessionSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureAssignmentDueSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureInvoiceDebtReminderEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);

        var count = await db.InAppNotifications
            .CountAsync(n => n.UserId == request.UserId && n.ReadAt == null, cancellationToken);
        return ServiceResult<NotificationUnreadCountDto>.Ok(new NotificationUnreadCountDto(count));
    }
}


