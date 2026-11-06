using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record SavePushSubscriptionCommand(int UserId, string Endpoint, string P256dh, string Auth)
    : IRequest<ServiceResult<PushSubscriptionStateDto>>;

public record RemovePushSubscriptionCommand(int UserId, string Endpoint) : IRequest<ServiceResult<PushSubscriptionStateDto>>;
