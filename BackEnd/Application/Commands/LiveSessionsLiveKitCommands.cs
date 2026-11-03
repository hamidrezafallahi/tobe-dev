using Common;
using MediatR;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>
/// Push every present participant's current classroom media rights to the LiveKit room (e.g. after mute-all).
/// Does nothing while the legacy mesh is the media provider.
/// </summary>
public record SyncLiveKitSessionPermissionsCommand(int SessionId) : IRequest<ServiceResult<object>>;
