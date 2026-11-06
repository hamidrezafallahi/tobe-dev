using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.Notifications;

public class GetPushConfigQueryHandler(IPushSender push)
    : IRequestHandler<GetPushConfigQuery, ServiceResult<PushConfigDto>>
{
    public Task<ServiceResult<PushConfigDto>> Handle(GetPushConfigQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(ServiceResult<PushConfigDto>.Ok(new PushConfigDto(push.Enabled, push.PublicKey)));
}
