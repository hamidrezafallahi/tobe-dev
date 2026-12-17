using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

public class GetNotificationBroadcastsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetNotificationBroadcastsQuery, ServiceResult<List<NotificationBroadcastDto>>>
{
    public async Task<ServiceResult<List<NotificationBroadcastDto>>> Handle(
        GetNotificationBroadcastsQuery request,
        CancellationToken cancellationToken)
    {
        var rows = await db.NotificationBroadcasts
            .OrderByDescending(b => b.PublishedAt).ThenByDescending(b => b.Id)
            .Take(50)
            .Select(b => new
            {
                b.Id,
                b.Audience,
                b.TargetId,
                b.TargetName,
                AuthorName = (b.Author.FirstName + " " + b.Author.LastName),
                b.Title,
                b.Body,
                b.RecipientCount,
                b.PublishedAt
            })
            .ToListAsync(cancellationToken);

        return ServiceResult<List<NotificationBroadcastDto>>.Ok(rows.Select(b => new NotificationBroadcastDto(
            b.Id,
            b.Audience.ToString(),
            b.TargetId,
            b.TargetName,
            b.AuthorName,
            b.Title,
            b.Body,
            b.RecipientCount,
            b.PublishedAt)).ToList());
    }
}

public class GetBroadcastAudienceCountQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetBroadcastAudienceCountQuery, ServiceResult<BroadcastAudienceCountDto>>
{
    public async Task<ServiceResult<BroadcastAudienceCountDto>> Handle(
        GetBroadcastAudienceCountQuery request,
        CancellationToken cancellationToken)
    {
        if (!BroadcastAudienceResolver.TryParse(request.Audience, out var audience))
            return ServiceResult<BroadcastAudienceCountDto>.Failed(BroadcastAudienceResolver.InvalidAudience);

        var recipients = await BroadcastAudienceResolver.ResolveAsync(
            db, audience, request.TargetId, request.CurrentUserId, cancellationToken);
        return recipients.TargetFound
            ? ServiceResult<BroadcastAudienceCountDto>.Ok(new BroadcastAudienceCountDto(recipients.UserIds.Count))
            : ServiceResult<BroadcastAudienceCountDto>.NotFound(BroadcastAudienceResolver.NotFoundMessage(audience));
    }
}
