using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public record GetPushConfigQuery : IRequest<ServiceResult<PushConfigDto>>;
