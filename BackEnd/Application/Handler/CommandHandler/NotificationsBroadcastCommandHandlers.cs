using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

public class SendNotificationBroadcastCommandValidator : AbstractValidator<SendNotificationBroadcastCommand>
{
    public SendNotificationBroadcastCommandValidator()
    {
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).MaximumLength(NotificationBroadcast.TitleMaxLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(NotificationBroadcast.BodyMaxLength);
    }
}

public class SendNotificationBroadcastCommandHandler(IUnitOfWork db, INotificationQueue queue)
    : IRequestHandler<SendNotificationBroadcastCommand, ServiceResult<NotificationBroadcastDto>>
{
    public async Task<ServiceResult<NotificationBroadcastDto>> Handle(
        SendNotificationBroadcastCommand request,
        CancellationToken cancellationToken)
    {
        if (!BroadcastAudienceResolver.TryParse(request.Audience, out var audience))
            return ServiceResult<NotificationBroadcastDto>.Failed(BroadcastAudienceResolver.InvalidAudience);

        if (!db.CourseClasses.HasLegacyCourseLink && audience == BroadcastAudience.Course)
            return ServiceResult<NotificationBroadcastDto>.Conflict("Course broadcasts are retired. Select Program or Class.");
        var recipients = await BroadcastAudienceResolver.ResolveAsync(
            db, audience, request.TargetId, request.CurrentUserId, cancellationToken);
        if (!recipients.TargetFound)
            return ServiceResult<NotificationBroadcastDto>.NotFound(BroadcastAudienceResolver.NotFoundMessage(audience));
        if (recipients.UserIds.Count == 0)
            return ServiceResult<NotificationBroadcastDto>.Failed("This audience has no recipients.");

        NotificationBroadcast broadcast;
        try
        {
            broadcast = NotificationBroadcast.Publish(
                audience,
                recipients.TargetName is null ? null : request.TargetId,
                recipients.TargetName,
                request.CurrentUserId,
                request.Title,
                request.Body,
                recipients.UserIds.Count);
        }
        catch (DomainException ex)
        {
            return ServiceResult<NotificationBroadcastDto>.Failed(ex.Message);
        }

        db.NotificationBroadcasts.Add(broadcast);
        await db.SaveChangesAsync(cancellationToken);

        var payload = JsonSerializer.Serialize(new { broadcastId = broadcast.Id });
        foreach (var userId in recipients.UserIds)
        {
            db.InAppNotifications.Add(InAppNotification.CreateInApp(
                userId,
                InAppNotification.TemplateBroadcast,
                broadcast.Title,
                broadcast.Body,
                InAppNotification.EntityNotificationBroadcast,
                broadcast.Id,
                payload));
        }
        await db.SaveChangesAsync(cancellationToken);

        queue.Enqueue(new UserNotificationMessage(
            recipients.UserIds, broadcast.Title, broadcast.Body, "/dashboard", $"broadcast-{broadcast.Id}",
            RelatedEntityType: InAppNotification.EntityNotificationBroadcast, RelatedEntityId: broadcast.Id));

        var authorName = await db.Users.Where(u => u.Id == request.CurrentUserId)
            .Select(u => (u.FirstName + " " + u.LastName)).FirstAsync(cancellationToken);
        return ServiceResult<NotificationBroadcastDto>.Ok(new NotificationBroadcastDto(
            broadcast.Id,
            broadcast.Audience.ToString(),
            broadcast.TargetId,
            broadcast.TargetName,
            authorName,
            broadcast.Title,
            broadcast.Body,
            broadcast.RecipientCount,
            broadcast.PublishedAt));
    }
}
