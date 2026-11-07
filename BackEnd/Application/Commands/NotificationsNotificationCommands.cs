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

public record MarkNotificationReadCommand(int NotificationId, int UserId)
    : IRequest<ServiceResult<InAppNotificationDto>>;

public record MarkAllNotificationsReadCommand(int UserId) : IRequest<ServiceResult<NotificationUnreadCountDto>>;

public record MarkRelatedNotificationsReadCommand(int UserId, string RelatedEntityType, int RelatedEntityId)
    : IRequest<ServiceResult<NotificationUnreadCountDto>>;

