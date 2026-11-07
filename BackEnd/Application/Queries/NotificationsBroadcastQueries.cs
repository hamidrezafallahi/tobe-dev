using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record GetNotificationBroadcastsQuery : IRequest<ServiceResult<List<NotificationBroadcastDto>>>;

public record GetBroadcastAudienceCountQuery(string? Audience, int? TargetId, int CurrentUserId)
    : IRequest<ServiceResult<BroadcastAudienceCountDto>>;
