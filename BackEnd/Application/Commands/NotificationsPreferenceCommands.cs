using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record SetMyNotificationPreferenceCommand(int UserId, string? Category, bool PushEnabled)
    : IRequest<ServiceResult<List<NotificationPreferenceDto>>>;
