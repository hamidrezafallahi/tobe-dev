using System.Collections.Concurrent;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.LiveSessions;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api.Hubs;

[Authorize]
public class ClassroomHub(IMediator mediator, IAppDbContext db, ILogger<ClassroomHub> logger) : Hub
{
    private static readonly ConcurrentDictionary<string, RoomConnection> Connections = new();

    public async Task JoinRoom(int sessionId)
    {
        var userId = Context.User?.GetUserId()
            ?? throw new HubException("Unauthorized.");

        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session is null || session.Status != LiveSessionStatus.Open)
            throw new HubException("Session is not open.");

        var activeCount = Connections.Count(kv => kv.Value.SessionId == sessionId);
        var alreadyIn = Connections.Any(kv =>
            kv.Value.SessionId == sessionId && kv.Value.UserId == userId);
        if (!alreadyIn && activeCount >= session.MaxParticipants)
            throw new HubException("Room is full (max 10 participants).");

        var joinResult = await mediator.Send(new JoinLiveSessionCommand(sessionId, userId));
        if (!joinResult.IsSuccess)
        {
            logger.LogWarning(
                "Classroom join denied SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId} Error={Error}",
                sessionId, userId, Context.ConnectionId, joinResult.Error);
            throw new HubException(joinResult.Error ?? "Unable to join room.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId));
        Connections[Context.ConnectionId] = new RoomConnection(sessionId, userId);

        logger.LogInformation(
            "Classroom join SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId} ParticipantCount={ParticipantCount}",
            sessionId, userId, Context.ConnectionId,
            Connections.Count(kv => kv.Value.SessionId == sessionId));

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        var role = Context.User?.GetRole() ?? string.Empty;

        await Clients.OthersInGroup(GroupName(sessionId)).SendAsync(
            "UserJoined",
            new
            {
                userId,
                fullName = user.FullName,
                connectionId = Context.ConnectionId,
                role
            });

        var peerConnectionIds = Connections
            .Where(kv => kv.Value.SessionId == sessionId && kv.Key != Context.ConnectionId)
            .Select(kv => kv.Key)
            .ToList();

        var peerUserIds = Connections
            .Where(kv => kv.Value.SessionId == sessionId && kv.Key != Context.ConnectionId)
            .Select(kv => kv.Value.UserId)
            .Distinct()
            .ToList();

        var users = await db.Users.AsNoTracking()
            .Where(u => peerUserIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync();

        var peers = Connections
            .Where(kv => kv.Value.SessionId == sessionId && kv.Key != Context.ConnectionId)
            .Select(kv =>
            {
                var name = users.FirstOrDefault(u => u.Id == kv.Value.UserId)?.FullName ?? $"User {kv.Value.UserId}";
                return new
                {
                    connectionId = kv.Key,
                    userId = kv.Value.UserId,
                    fullName = name
                };
            })
            .ToList();

        await Clients.Caller.SendAsync("RoomState", new
        {
            sessionId,
            session.RoomCode,
            session.TeacherUserId,
            selfConnectionId = Context.ConnectionId,
            selfUserId = userId,
            peers,
            maxParticipants = session.MaxParticipants,
            participantCount = peers.Count + 1
        });
    }

    public async Task LeaveRoom()
    {
        if (!Connections.TryRemove(Context.ConnectionId, out var conn))
            return;

        await mediator.Send(new LeaveLiveSessionCommand(conn.SessionId, conn.UserId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(conn.SessionId));
        logger.LogInformation(
            "Classroom leave SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId}",
            conn.SessionId, conn.UserId, Context.ConnectionId);
        await Clients.OthersInGroup(GroupName(conn.SessionId)).SendAsync(
            "UserLeft",
            new { userId = conn.UserId, connectionId = Context.ConnectionId });
    }

    public async Task SendChat(string message)
    {
        var conn = RequireConnection();
        var result = await mediator.Send(new SaveChatMessageCommand(conn.SessionId, conn.UserId, message));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Failed to send chat.");

        await Clients.Group(GroupName(conn.SessionId)).SendAsync("ChatMessage", result.Data);
    }

    /// <summary>
    /// WebRTC signaling — route opaque payload to a specific peer connection.
    /// </summary>
    public async Task SendSignal(string targetConnectionId, object payload)
    {
        var conn = RequireConnection();
        if (string.IsNullOrWhiteSpace(targetConnectionId))
            throw new HubException("targetConnectionId required.");

        try
        {
            await Clients.Client(targetConnectionId).SendAsync("Signal", new
            {
                fromConnectionId = Context.ConnectionId,
                payload
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Classroom signal error SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId} TargetConnectionId={TargetConnectionId}",
                conn.SessionId, conn.UserId, Context.ConnectionId, targetConnectionId);
            throw new HubException("Signal failed.");
        }
    }

    public async Task BroadcastWhiteboard(object ops)
    {
        var conn = RequireConnection();
        await Clients.OthersInGroup(GroupName(conn.SessionId)).SendAsync("WhiteboardOps", ops);
    }

    public async Task ShareLibraryItem(int libraryItemId)
    {
        var conn = RequireConnection();
        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == libraryItemId)
            ?? throw new HubException("Library item not found.");

        await Clients.Group(GroupName(conn.SessionId)).SendAsync("LibraryShared", new
        {
            item.Id,
            item.Title,
            item.FilePath,
            item.MimeType,
            MediaType = item.MediaType.ToString(),
            sharedByUserId = conn.UserId
        });
    }

    public async Task SetMediaPermission(int userId, bool audio, bool video)
    {
        var conn = RequireConnection();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new SetParticipantMediaCommand(
            conn.SessionId, conn.UserId, userId, audio, video));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Failed to set media permission.");

        await Clients.Group(GroupName(conn.SessionId)).SendAsync("MediaPermissionChanged", new
        {
            userId,
            hasAudio = audio,
            hasVideo = video
        });
    }

    public async Task MuteAll()
    {
        var conn = RequireConnection();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var participants = await db.LiveSessionParticipants
            .Where(p => p.LiveSessionId == conn.SessionId && p.LeftAt == null && p.UserId != conn.UserId)
            .ToListAsync();

        foreach (var p in participants)
        {
            p.SetMediaPermission(false, p.HasVideo, conn.UserId);
            await Clients.Group(GroupName(conn.SessionId)).SendAsync("MediaPermissionChanged", new
            {
                userId = p.UserId,
                hasAudio = false,
                hasVideo = p.HasVideo
            });
        }

        await db.SaveChangesAsync();
    }

    public async Task Kick(int userId)
    {
        var conn = RequireConnection();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        await mediator.Send(new LeaveLiveSessionCommand(conn.SessionId, userId));

        var targets = Connections
            .Where(kv => kv.Value.SessionId == conn.SessionId && kv.Value.UserId == userId)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var connectionId in targets)
        {
            Connections.TryRemove(connectionId, out _);
            await Clients.Client(connectionId).SendAsync("Kicked", new { userId, connectionId });
            await Groups.RemoveFromGroupAsync(connectionId, GroupName(conn.SessionId));
        }

        await Clients.Group(GroupName(conn.SessionId)).SendAsync("UserLeft", new { userId, kicked = true });
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Connections.TryRemove(Context.ConnectionId, out var conn))
        {
            await mediator.Send(new LeaveLiveSessionCommand(conn.SessionId, conn.UserId));
            logger.LogInformation(
                "Classroom disconnect SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId}",
                conn.SessionId, conn.UserId, Context.ConnectionId);
            await Clients.OthersInGroup(GroupName(conn.SessionId)).SendAsync(
                "UserLeft",
                new { userId = conn.UserId, connectionId = Context.ConnectionId });
        }

        await base.OnDisconnectedAsync(exception);
    }

    private RoomConnection RequireConnection()
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var conn))
            throw new HubException("Join a room first.");
        return conn;
    }

    private async Task EnsureTeacherAsync(int sessionId, int userId)
    {
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == sessionId)
            ?? throw new HubException("Session not found.");
        if (session.TeacherUserId != userId)
            throw new HubException("Teacher only.");
    }

    private static string GroupName(int sessionId) => $"session-{sessionId}";

    private sealed record RoomConnection(int SessionId, int UserId);
}
