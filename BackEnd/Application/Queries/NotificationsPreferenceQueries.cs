using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record GetMyNotificationPreferencesQuery(int UserId)
    : IRequest<ServiceResult<List<NotificationPreferenceDto>>>;
