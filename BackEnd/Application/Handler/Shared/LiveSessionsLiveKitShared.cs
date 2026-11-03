using Common;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>
/// Keeps the LiveKit room in step with classroom decisions taken on the backend (grant/revoke a student's
/// microphone or camera, mute-all, kick, close). The SFU then enforces them too, instead of trusting each
/// browser to stop sending. A no-op while the legacy mesh is the provider.
/// </summary>
public sealed class LiveKitPermissionSync(
    IUnitOfWork db,
    IMediaProviderResolver provider,
    IOptions<LiveKitOptions> options,
    ILiveKitRoomService rooms,
    ILogger<LiveKitPermissionSync> logger)
{
    public async Task SyncParticipantAsync(int sessionId, int userId, CancellationToken ct)
    {
        if (!provider.LiveKitEnabled)
            return;

        var session = await db.LiveSessions.AsNoTracking()
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
            return;

        var settings = options.Value;
        var room = LiveKitNaming.RoomName(settings, sessionId);
        var identity = LiveKitNaming.ParticipantIdentity(settings, sessionId, userId);
        var participant = await db.LiveSessionParticipants.AsNoTracking()
            .FirstOrDefaultAsync(p => p.LiveSessionId == sessionId && p.UserId == userId && p.LeftAt == null, ct);

        if (participant is null || participant.IsKicked || !participant.IsAdmitted)
        {
            await rooms.RemoveParticipantAsync(room, identity, ct);
            return;
        }

        var role = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Role != null ? u.Role.Name : null)
            .FirstOrDefaultAsync(ct);
        var grant = LiveKitGrant.For(
            LiveKitNaming.IsModerator(session, userId, role),
            participant.HasAudio,
            participant.HasVideo);
        await rooms.UpdateParticipantAsync(room, identity, grant, ct);
    }

    public async Task SyncSessionAsync(int sessionId, CancellationToken ct)
    {
        if (!provider.LiveKitEnabled)
            return;

        var userIds = await db.LiveSessionParticipants.AsNoTracking()
            .Where(p => p.LiveSessionId == sessionId && p.LeftAt == null && p.IsAdmitted)
            .Select(p => p.UserId)
            .ToListAsync(ct);
        foreach (var userId in userIds)
            await SyncParticipantAsync(sessionId, userId, ct);
    }

    public async Task CloseRoomAsync(int sessionId, CancellationToken ct)
    {
        if (!provider.LiveKitEnabled)
            return;
        var room = LiveKitNaming.RoomName(options.Value, sessionId);
        if (await rooms.DeleteRoomAsync(room, ct))
            logger.LogInformation("LiveKit room {Room} closed with its session.", room);
    }
}

public class SyncLiveKitSessionPermissionsCommandHandler(LiveKitPermissionSync sync)
    : IRequestHandler<SyncLiveKitSessionPermissionsCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(SyncLiveKitSessionPermissionsCommand request, CancellationToken cancellationToken)
    {
        await sync.SyncSessionAsync(request.SessionId, cancellationToken);
        return ServiceResult<object>.Ok(new { synced = true });
    }
}

/// <summary>
/// After the teacher grants or revokes a student's microphone/camera (hub or REST), update that participant's
/// LiveKit publish rights before the hub tells the browsers, so a granted student can publish right away.
/// </summary>
public sealed class LiveKitSetMediaSyncBehavior(LiveKitPermissionSync sync)
    : IPipelineBehavior<SetParticipantMediaCommand, ServiceResult<LiveSessionParticipantDto>>
{
    public async Task<ServiceResult<LiveSessionParticipantDto>> Handle(
        SetParticipantMediaCommand request,
        RequestHandlerDelegate<ServiceResult<LiveSessionParticipantDto>> next,
        CancellationToken cancellationToken)
    {
        var result = await next();
        if (result.IsSuccess)
            await sync.SyncParticipantAsync(request.SessionId, request.UserId, cancellationToken);
        return result;
    }
}

/// <summary>A kicked participant is removed from the LiveKit room as well, not only from the roster.</summary>
public sealed class LiveKitKickSyncBehavior(LiveKitPermissionSync sync)
    : IPipelineBehavior<KickParticipantCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        KickParticipantCommand request,
        RequestHandlerDelegate<ServiceResult<object>> next,
        CancellationToken cancellationToken)
    {
        var result = await next();
        if (result.IsSuccess)
            await sync.SyncParticipantAsync(request.SessionId, request.TargetUserId, cancellationToken);
        return result;
    }
}

/// <summary>Closing a session ends its LiveKit room, so no media keeps flowing after the class is over.</summary>
public sealed class LiveKitCloseSyncBehavior(LiveKitPermissionSync sync)
    : IPipelineBehavior<CloseLiveSessionCommand, ServiceResult<LiveSessionDto>>
{
    public async Task<ServiceResult<LiveSessionDto>> Handle(
        CloseLiveSessionCommand request,
        RequestHandlerDelegate<ServiceResult<LiveSessionDto>> next,
        CancellationToken cancellationToken)
    {
        var result = await next();
        if (result.IsSuccess)
            await sync.CloseRoomAsync(request.SessionId, cancellationToken);
        return result;
    }
}
