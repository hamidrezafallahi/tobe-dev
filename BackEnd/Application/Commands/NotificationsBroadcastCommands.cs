using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record SendNotificationBroadcastCommand(
    string? Audience,
    int? TargetId,
    string? Title,
    string Body,
    int CurrentUserId) : IRequest<ServiceResult<NotificationBroadcastDto>>;
