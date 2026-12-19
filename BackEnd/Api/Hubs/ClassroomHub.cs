using System.Collections.Concurrent;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.SessionQuality;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.LiveSessions;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Hubs;

[Authorize]
public partial class ClassroomHub(
    IMediator mediator,
    IUnitOfWork db,
    ISessionQualityStore qualityStore,
    IOptions<RecordingOptions> recordingOptions,
    ISharedPlaybackResolver sharedPlayback,
    IServerMediaPlayer serverMedia,
    ILogger<ClassroomHub> logger) : Hub
{
    private IMediator Mediator => mediator;
    private IUnitOfWork Db => db;

    private static readonly ConcurrentDictionary<string, RoomConnection> Connections = new();
    // Bound the number of locks; the same session/user always takes the same stripe.
    // A transport disconnect must not mark the participant left after a replacement
    // connection has already read its presence and joined.
    private static readonly SemaphoreSlim[] PresenceLocks =
        Enumerable.Range(0, 256).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private sealed class PresenceLease(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }

    private static async Task<PresenceLease> LockPresenceAsync(int sessionId, int userId)
    {
        var gate = PresenceLocks[(int)((uint)HashCode.Combine(sessionId, userId) % (uint)PresenceLocks.Length)];
        await gate.WaitAsync();
        return new PresenceLease(gate);
    }
    private static readonly ConcurrentDictionary<string, WhiteboardRoomState> Whiteboards = new();
    private static readonly ConcurrentDictionary<string, SharedLibraryState> SharedLibraries = new();
    private static readonly ConcurrentDictionary<string, SharedLibraryState> ClassroomMediaShares = new();
    /// <summary>P080 — in-memory breakout (2 groups) per RoomCode.</summary>
    private static readonly ConcurrentDictionary<string, BreakoutRoomState> Breakouts = new();
    /// <summary>Pending student AV requests, keyed by "{roomCode}:{userId}".</summary>
    private static readonly ConcurrentDictionary<string, MediaRequest> MediaRequests = new();

    public async Task JoinRoom(int sessionId)
    {
        var userId = Context.User?.GetUserId()
            ?? throw new HubException("Unauthorized.");

        // Acquire before any tracked session/participant reads.
        using var presence = await LockPresenceAsync(sessionId, userId);
        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session is null || session.Status != LiveSessionStatus.Open)
            throw new HubException("Session is not open.");

        // RoomCode is globally unique — avoids cross-test collision on SessionId with static Connections.
        var roomCode = session.RoomCode;
        var activeCount = Connections.Count(kv => kv.Value.RoomCode == roomCode);
        var alreadyIn = Connections.Any(kv =>
            kv.Value.RoomCode == roomCode && kv.Value.UserId == userId);
        if (!alreadyIn && activeCount >= session.MaxParticipants)
            throw new HubException("Room is full (10/10).");

        var joinResult = await mediator.Send(new JoinLiveSessionCommand(sessionId, userId));
        if (!joinResult.IsSuccess || joinResult.Data is null)
        {
            logger.LogWarning(
                "Classroom join denied SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId} Error={Error}",
                sessionId, userId, Context.ConnectionId, joinResult.Error);
            throw new HubException(joinResult.Error ?? "Unable to join room.");
        }

        var admitted = joinResult.Data.IsAdmitted;

        // A reconnect can arrive before the old transport invokes OnDisconnectedAsync.
        // Remove the old room connection first so it cannot leave a duplicate tile.
        var staleConnections = Connections
            .Where(kv => kv.Key != Context.ConnectionId
                         && kv.Value.RoomCode == roomCode
                         && kv.Value.UserId == userId)
            .ToList();
        foreach (var stale in staleConnections)
        {
            Connections.TryRemove(stale.Key, out _);
            await Groups.RemoveFromGroupAsync(stale.Key, GroupName(roomCode));
            await Groups.RemoveFromGroupAsync(stale.Key, WaitingGroupName(roomCode));
            await Clients.Group(GroupName(roomCode)).SendAsync("UserLeft", new
            {
                userId,
                connectionId = stale.Key
            });
        }

        int? breakoutGroup = null;
        if (admitted
            && userId != session.TeacherUserId
            && Breakouts.TryGetValue(roomCode, out var joinBo)
            && joinBo.Active)
        {
            breakoutGroup = AssignBreakoutGroup(joinBo, userId);
        }

        Connections[Context.ConnectionId] = new RoomConnection(
            sessionId, userId, roomCode, admitted, breakoutGroup);

        logger.LogInformation(
            "Classroom join SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId} Admitted={Admitted} ParticipantCount={ParticipantCount}",
            sessionId, userId, Context.ConnectionId, admitted,
            Connections.Count(kv => kv.Value.RoomCode == roomCode));

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        var role = Context.User?.GetRole() ?? string.Empty;

        if (!admitted)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, WaitingGroupName(roomCode));
            await Clients.Group(GroupName(roomCode)).SendAsync("WaitingParticipant", new
            {
                userId,
                fullName = user.FullName,
                connectionId = Context.ConnectionId
            });
            await Clients.Caller.SendAsync("RoomState", await BuildRoomStateAsync(
                session, userId, admitted: false));
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(roomCode));

        if (userId == session.TeacherUserId)
        {
            var teacherRow = await db.LiveSessionParticipants
                .FirstOrDefaultAsync(p =>
                    p.LiveSessionId == sessionId
                    && p.UserId == userId
                    && p.LeftAt == null);
            teacherRow?.SetMediaPermission(true, true, userId);
            if (teacherRow is not null)
                await db.SaveChangesAsync();
        }

        var selfConn = Connections[Context.ConnectionId];
        Breakouts.TryGetValue(roomCode, out var activeBo);
        var joinRecipients = Connections
            .Where(kv => kv.Value.RoomCode == roomCode
                         && kv.Value.IsAdmitted
                         && kv.Key != Context.ConnectionId
                         && CanInteractInBreakout(activeBo, session.TeacherUserId, selfConn, kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        if (joinRecipients.Count > 0)
        {
            await Clients.Clients(joinRecipients).SendAsync(
                "UserJoined",
                new
                {
                    userId,
                    fullName = user.FullName,
                    connectionId = Context.ConnectionId,
                    role,
                    breakoutGroup,
                    hasAudio = userId == session.TeacherUserId || joinResult.Data.HasAudio,
                    hasVideo = userId == session.TeacherUserId || joinResult.Data.HasVideo
                });
        }

        await Clients.Caller.SendAsync("RoomState", await BuildRoomStateAsync(
            session, userId, admitted: true));
        await SendChatHistoryAsync(Context.ConnectionId, sessionId);
        if (Breakouts.TryGetValue(roomCode, out var joinedBo) && joinedBo.Active)
            await Clients.Caller.SendAsync("BreakoutChanged", BuildBreakoutPayload(joinedBo));

        var board = Whiteboards.GetOrAdd(roomCode, _ => new WhiteboardRoomState());
        await Clients.Caller.SendAsync("WhiteboardState", board.ToSnapshot());

        if (SharedLibraries.TryGetValue(roomCode, out var shared) && shared.Payload is not null)
        {
            await Clients.Caller.SendAsync("LibraryShareState", shared.Payload);
            if (shared.Playback is not null)
                await Clients.Caller.SendAsync("LibraryPlaybackState", shared.Playback);
        }
        if (ClassroomMediaShares.TryGetValue(roomCode, out var classroomMedia) && classroomMedia.Payload is not null)
        {
            await Clients.Caller.SendAsync("ClassroomMediaStarted", classroomMedia.Payload);
            if (classroomMedia.Playback is not null)
                await Clients.Caller.SendAsync("ClassroomMediaPlaybackState", classroomMedia.Playback);
        }
    }

    public async Task LeaveRoom()
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var current))
            return;
        using var presence = await LockPresenceAsync(current.SessionId, current.UserId);
        if (!Connections.TryRemove(Context.ConnectionId, out var conn))
            return;

        if (!HasOtherConnection(conn))
            await mediator.Send(new LeaveLiveSessionCommand(conn.SessionId, conn.UserId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(conn.RoomCode));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, WaitingGroupName(conn.RoomCode));
        logger.LogInformation(
            "Classroom leave SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId}",
            conn.SessionId, conn.UserId, Context.ConnectionId);

        if (conn.IsAdmitted)
        {
            ClearMediaRequestIfUserGone(conn.RoomCode, conn.UserId);
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
                "UserLeft",
                new { userId = conn.UserId, connectionId = Context.ConnectionId });
            MaybeDropRoomState(conn.RoomCode);
        }
        else
        {
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
                "WaitingParticipantLeft",
                new { userId = conn.UserId, connectionId = Context.ConnectionId });
        }
    }

    public async Task SendChat(string message)
    {
        var conn = RequireAdmitted();
        var result = await mediator.Send(new SaveChatMessageCommand(conn.SessionId, conn.UserId, message));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Failed to send chat.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ChatMessage", result.Data);
    }

    /// <summary>P078 — client-reported WebRTC packet-loss proxy sample (Dev telemetry).</summary>
    public Task ReportSessionQuality(
        string peerConnectionId,
        int peerUserId,
        double packetLossPercent,
        long packetsLost,
        long packetsReceived,
        double? rttMs)
    {
        var conn = RequireAdmitted();
        if (string.IsNullOrWhiteSpace(peerConnectionId))
            throw new HubException("peerConnectionId required.");

        var loss = Math.Clamp(packetLossPercent, 0, 100);
        var sample = new SessionQualitySampleDto(
            DateTime.UtcNow,
            conn.SessionId,
            conn.UserId,
            peerConnectionId.Trim(),
            peerUserId,
            Math.Round(loss, 2),
            Math.Max(0, packetsLost),
            Math.Max(0, packetsReceived),
            rttMs is null ? null : Math.Round(rttMs.Value, 1));

        qualityStore.Add(sample);
        logger.LogInformation(
            "SessionQuality SessionId={SessionId} ReporterUserId={ReporterUserId} PeerUserId={PeerUserId} PeerConnectionId={PeerConnectionId} PacketLossPercent={PacketLossPercent} PacketsLost={PacketsLost} PacketsReceived={PacketsReceived} RttMs={RttMs}",
            sample.SessionId,
            sample.ReporterUserId,
            sample.PeerUserId,
            sample.PeerConnectionId,
            sample.PacketLossPercent,
            sample.PacketsLost,
            sample.PacketsReceived,
            sample.RttMs);

        return Task.CompletedTask;
    }

    public async Task HideChatMessage(int messageId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new HideChatMessageCommand(conn.SessionId, conn.UserId, messageId));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Hide failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ChatMessageHidden", new
        {
            id = result.Data.Id,
            isHidden = true
        });
    }

    public async Task DeleteChatMessage(int messageId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new DeleteChatMessageCommand(conn.SessionId, conn.UserId, messageId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Delete failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ChatMessageDeleted", new
        {
            id = messageId
        });
    }

    /// <summary>
    /// WebRTC signaling — route opaque payload to a specific peer connection.
    /// </summary>
    public async Task SendSignal(string targetConnectionId, object payload)
    {
        var conn = RequireAdmitted();
        if (string.IsNullOrWhiteSpace(targetConnectionId))
            throw new HubException("targetConnectionId required.");

        if (!Connections.TryGetValue(targetConnectionId, out var target)
            || target.RoomCode != conn.RoomCode
            || !target.IsAdmitted)
            throw new HubException("Target peer not in this room.");

        Breakouts.TryGetValue(conn.RoomCode, out var bo);
        var session = await db.LiveSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == conn.SessionId)
            ?? throw new HubException("Session not found.");
        if (!CanInteractInBreakout(bo, session.TeacherUserId, conn, target))
            throw new HubException("Breakout: peers are in different groups.");

        try
        {
            await Clients.Client(targetConnectionId).SendAsync("Signal", new
            {
                fromConnectionId = Context.ConnectionId,
                payload
            });
        }
        catch (HubException)
        {
            throw;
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

    /// <summary>P080 — teacher starts 2-group breakout (round-robin students).</summary>
    public Task StartBreakout() => StartBreakoutGroups(2, 0, null, null);

    /// <summary>
    /// Breakouts v2 — N groups (2–5), optional timer (minutes, 0 = none), task card text and target words.
    /// Students are spread round-robin; the teacher stays ungrouped and can hop between groups.
    /// </summary>
    public async Task StartBreakoutGroups(int groupCount, int minutes, string? task, string[]? words)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == conn.SessionId)
            ?? throw new HubException("Session not found.");

        var state = Breakouts.GetOrAdd(conn.RoomCode, _ => new BreakoutRoomState());
        lock (state.Gate)
        {
            if (state.Active)
                throw new HubException("Breakout already active.");

            var studentUserIds = Connections
                .Where(kv => kv.Value.RoomCode == conn.RoomCode
                             && kv.Value.IsAdmitted
                             && kv.Value.UserId != session.TeacherUserId)
                .Select(kv => kv.Value.UserId)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            if (studentUserIds.Count < 2)
                throw new HubException("Need at least 2 students for breakout.");

            var groups = Math.Clamp(groupCount, 2, Math.Min(5, studentUserIds.Count));
            state.Assignments.Clear();
            for (var i = 0; i < studentUserIds.Count; i++)
                state.Assignments[studentUserIds[i]] = (i % groups) + 1;
            state.GroupCount = groups;
            state.EndsAtUtc = minutes > 0 ? DateTime.UtcNow.AddMinutes(Math.Min(minutes, 60)) : null;
            state.Task = string.IsNullOrWhiteSpace(task) ? null : task.Trim()[..Math.Min(task.Trim().Length, 600)];
            state.Words = (words ?? [])
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Select(w => w.Trim())
                .Where(w => w.Length <= 60)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .ToList();
            state.HelpGroups.Clear();
            state.TeacherFocusGroup = null;
            state.TeacherBroadcast = false;
            state.LastMessage = null;
            state.Active = true;
        }

        foreach (var kv in Connections.Where(kv => kv.Value.RoomCode == conn.RoomCode).ToList())
        {
            int? group = null;
            lock (state.Gate)
            {
                if (state.Assignments.TryGetValue(kv.Value.UserId, out var g))
                    group = g;
            }

            Connections[kv.Key] = kv.Value with { BreakoutGroup = group };
        }

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
            "BreakoutChanged",
            BuildBreakoutPayload(state));
        await PushPersonalizedRoomStateAsync(session);
    }

    /// <summary>P080 — end breakout; everyone returns to main room mesh.</summary>
    public async Task EndBreakout()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        if (!Breakouts.TryGetValue(conn.RoomCode, out var state) || !state.Active)
            throw new HubException("Breakout is not active.");

        lock (state.Gate)
        {
            state.Active = false;
            state.Assignments.Clear();
            state.HelpGroups.Clear();
            state.EndsAtUtc = null;
            state.TeacherFocusGroup = null;
            state.TeacherBroadcast = false;
            state.LastMessage = null;
        }

        foreach (var kv in Connections.Where(kv => kv.Value.RoomCode == conn.RoomCode).ToList())
            Connections[kv.Key] = kv.Value with { BreakoutGroup = null };

        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == conn.SessionId)
            ?? throw new HubException("Session not found.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
            "BreakoutChanged",
            BuildBreakoutPayload(state));
        await PushPersonalizedRoomStateAsync(session);
    }

    public async Task BroadcastWhiteboard(object ops)
    {
        var conn = RequireAdmitted();
        var board = Whiteboards.GetOrAdd(conn.RoomCode, _ => new WhiteboardRoomState());
        var type = ReadOpType(ops);

        if (string.Equals(type, "clear", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureTeacherAsync(conn.SessionId, conn.UserId);
            var clearOp = board.Clear();
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync("WhiteboardOps", clearOp);
            return;
        }

        var stamped = board.Append(ops, type);
        await Clients.OthersInGroup(GroupName(conn.RoomCode)).SendAsync("WhiteboardOps", stamped);
    }

    /// <summary>P075 — teacher-only clear; resets room whiteboard state for all peers.</summary>
    public async Task ClearWhiteboard()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var board = Whiteboards.GetOrAdd(conn.RoomCode, _ => new WhiteboardRoomState());
        var clearOp = board.Clear();
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("WhiteboardOps", clearOp);
    }

    public async Task ShareLibraryItem(int libraryItemId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == libraryItemId)
            ?? throw new HubException("Library item not found.");

        var payload = SharedMediaPayload.From(item, conn.UserId);

        if (ClassroomMediaShares.TryRemove(conn.RoomCode, out var replaced) && IsServerPlayback(replaced))
            await serverMedia.StopAsync(conn.SessionId, Context.ConnectionAborted);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ClassroomMediaStopped");

        SharedLibraries.AddOrUpdate(
            conn.RoomCode,
            _ => new SharedLibraryState(payload, item.Id),
            (_, existing) =>
            {
                existing.Set(payload, item.Id);
                return existing;
            });

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LibraryShared", payload);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LibraryPlaybackState", new
        {
            action = "pause",
            position = 0d,
            revision = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        });
    }

    public async Task SetLibraryPlayback(string action, double position, long revision)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        if (action is not ("play" or "pause" or "seek"))
            throw new HubException("Unsupported playback action.");
        if (double.IsNaN(position) || double.IsInfinity(position) || position < 0)
            throw new HubException("Invalid playback position.");

        if (!SharedLibraries.TryGetValue(conn.RoomCode, out var shared) || shared.Payload is null)
            throw new HubException("No shared library item.");

        var playback = new
        {
            action,
            position,
            revision
        };
        shared.SetPlayback(action, position, revision);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LibraryPlaybackState", playback);
    }

    /// <summary>P076 — teacher stops sharing; all peers clear the shared media panel.</summary>
    public async Task ClearSharedLibrary()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        if (SharedLibraries.TryGetValue(conn.RoomCode, out var shared))
            shared.Clear();

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LibraryShareCleared", new
        {
            sessionId = conn.SessionId
        });
    }

    public async Task StartClassroomMedia(int libraryItemId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == libraryItemId)
            ?? throw new HubException("Library item not found.");
        var payload = SharedMediaPayload.From(item, conn.UserId);
        var wasOnServer = ClassroomMediaShares.TryGetValue(conn.RoomCode, out var previous) && IsServerPlayback(previous);
        if (sharedPlayback.ServerPlayback && item.MediaType is MediaType.Audio or MediaType.Video)
        {
            // The bot replaces whatever it was playing in this room.
            var info = await serverMedia.StartAsync(conn.SessionId, item.FilePath, 0, playing: false, Context.ConnectionAborted);
            if (info is not null)
                payload = payload with { Delivery = SharedMediaDelivery.Server, DurationSec = info.DurationSec, HasVideo = info.HasVideo };
            else
            {
                logger.LogWarning("Media bot could not start library item {ItemId} for session {SessionId}; it plays in the browsers.",
                    item.Id, conn.SessionId);
                if (wasOnServer)
                    await serverMedia.StopAsync(conn.SessionId, Context.ConnectionAborted);
            }
        }
        else if (wasOnServer)
            await serverMedia.StopAsync(conn.SessionId, Context.ConnectionAborted);
        SharedLibraries.TryRemove(conn.RoomCode, out _);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LibraryShareCleared", new
        {
            sessionId = conn.SessionId
        });
        ClassroomMediaShares.AddOrUpdate(
            conn.RoomCode,
            _ => new SharedLibraryState(payload, item.Id),
            (_, state) => { state.Set(payload, item.Id); return state; });
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ClassroomMediaStarted", payload);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ClassroomMediaPlaybackState", new
        {
            action = "pause",
            position = 0d,
            revision = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        });
    }

    public async Task StopClassroomMedia()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        if (ClassroomMediaShares.TryRemove(conn.RoomCode, out var stopped) && IsServerPlayback(stopped))
            await serverMedia.StopAsync(conn.SessionId, Context.ConnectionAborted);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ClassroomMediaStopped");
    }

    public async Task SetClassroomMediaPlayback(string action, double position, long revision)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        if (action is not ("play" or "pause" or "seek") || double.IsNaN(position) || double.IsInfinity(position) || position < 0)
            throw new HubException("Invalid classroom playback command.");
        if (!ClassroomMediaShares.TryGetValue(conn.RoomCode, out var shared) || shared.Payload is null)
            throw new HubException("No classroom media is active.");
        shared.SetPlayback(action, position, revision);
        if (IsServerPlayback(shared) && !await serverMedia.ControlAsync(conn.SessionId, action, position, Context.ConnectionAborted))
            logger.LogWarning("Media bot did not take {Action} for session {SessionId}.", action, conn.SessionId);
        // Same shape as for someone joining later: "playing" says whether a seek leaves the media running.
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ClassroomMediaPlaybackState", shared.Playback);
    }

    public async Task RequestMedia(bool audio, bool video)
    {
        var conn = RequireAdmitted();
        var session = await db.LiveSessions.FirstOrDefaultAsync(s => s.Id == conn.SessionId)
            ?? throw new HubException("Session not found.");
        if (conn.UserId == session.TeacherUserId)
            return;

        var requester = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == conn.UserId);
        var requestPayload = new
        {
            userId = conn.UserId,
            audio,
            video,
            fullName = requester?.FullName ?? $"User {conn.UserId}"
        };

        if (!audio && !video)
        {
            ClearMediaRequest(conn.RoomCode, conn.UserId);
            await BroadcastMediaPermissionRequested(conn.RoomCode, session.TeacherUserId, requestPayload);
            return;
        }

        MediaRequests[MediaRequestKey(conn.RoomCode, conn.UserId)] = new MediaRequest(audio, video);
        await BroadcastMediaPermissionRequested(conn.RoomCode, session.TeacherUserId, requestPayload);
    }

    private async Task BroadcastMediaPermissionRequested(string roomCode, int teacherUserId, object payload)
    {
        await Clients.Group(GroupName(roomCode)).SendAsync("MediaPermissionRequested", payload);
        var teacherConnections = Connections
            .Where(kv => kv.Value.RoomCode == roomCode
                         && kv.Value.IsAdmitted
                         && kv.Value.UserId == teacherUserId)
            .Select(kv => kv.Key)
            .ToList();
        if (teacherConnections.Count == 0) return;
        await Clients.Clients(teacherConnections).SendAsync("MediaPermissionRequested", payload);
    }

    public async Task SetMediaPermission(int userId, bool audio, bool video)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new SetParticipantMediaCommand(
            conn.SessionId, conn.UserId, userId, audio, video));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Failed to set media permission.");

        ClearMediaRequest(conn.RoomCode, userId);

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("MediaPermissionChanged", new
        {
            userId,
            hasAudio = audio,
            hasVideo = video
        });
    }

    public async Task MuteAll()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var participants = await db.LiveSessionParticipants
            .Where(p => p.LiveSessionId == conn.SessionId
                        && p.LeftAt == null
                        && p.IsAdmitted
                        && p.UserId != conn.UserId)
            .ToListAsync();

        foreach (var p in participants)
        {
            p.SetMediaPermission(false, p.HasVideo, conn.UserId);
            ClearMediaRequest(conn.RoomCode, p.UserId);
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync("MediaPermissionChanged", new
            {
                userId = p.UserId,
                hasAudio = false,
                hasVideo = p.HasVideo
            });
        }

        await db.SaveChangesAsync();
        // LiveKit provider: revoke the microphones on the media server too (no-op for the legacy mesh).
        await mediator.Send(new SyncLiveKitSessionPermissionsCommand(conn.SessionId));
    }

    public async Task Kick(int userId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new KickParticipantCommand(conn.SessionId, conn.UserId, userId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Kick failed.");

        var kickedPayload = new { userId, kicked = true };
        await Clients.User(userId.ToString()).SendAsync("Kicked", kickedPayload);

        var targets = Connections
            .Where(kv => kv.Value.RoomCode == conn.RoomCode && kv.Value.UserId == userId)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var connectionId in targets)
        {
            Connections.TryRemove(connectionId, out var removed);
            await Clients.Client(connectionId).SendAsync("Kicked", new { userId, connectionId, kicked = true });
            await Clients.Client(connectionId).SendAsync("UserLeft", new { userId, connectionId, kicked = true });
            if (removed is not null)
            {
                await Groups.RemoveFromGroupAsync(connectionId, GroupName(removed.RoomCode));
                await Groups.RemoveFromGroupAsync(connectionId, WaitingGroupName(removed.RoomCode));
            }
            ClearMediaRequestIfUserGone(conn.RoomCode, userId);
            var leftPayload = new { userId, connectionId, kicked = true };
            await Clients.Caller.SendAsync("UserLeft", leftPayload);
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync("UserLeft", leftPayload);
        }

        if (targets.Count == 0)
        {
            ClearMediaRequest(conn.RoomCode, userId);
            await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
                "UserLeft",
                new { userId, kicked = true });
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
            "WaitingParticipantLeft",
            new { userId, connectionId = (string?)null });
    }

    public async Task SetLockJoin(bool locked)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new SetSessionLockJoinCommand(conn.SessionId, conn.UserId, locked));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Failed to update lock.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("LockJoinChanged", new
        {
            lockJoin = result.Data.LockJoin,
            sessionId = conn.SessionId
        });
    }

    public Task UnlockJoin() => SetLockJoin(false);

    /// <summary>P081 — start recording metadata.</summary>
    public async Task StartRecording()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new StartSessionRecordingCommand(conn.SessionId, conn.UserId));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Start recording failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("RecordingChanged", new
        {
            recordingStatus = result.Data.RecordingStatus,
            recordingStartedAt = result.Data.RecordingStartedAt,
            recordingEndedAt = result.Data.RecordingEndedAt,
            recordingPath = result.Data.RecordingPath,
            recordingFailureReason = result.Data.RecordingFailureReason
        });
    }

    /// <summary>P081 — stop → Available (path) or Failed.</summary>
    public async Task StopRecording(bool failed = false, string? path = null, string? failureReason = null)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new StopSessionRecordingCommand(
            conn.SessionId, conn.UserId, failed, path, failureReason));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Stop recording failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("RecordingChanged", new
        {
            recordingStatus = result.Data.RecordingStatus,
            recordingStartedAt = result.Data.RecordingStartedAt,
            recordingEndedAt = result.Data.RecordingEndedAt,
            recordingPath = result.Data.RecordingPath,
            recordingFailureReason = result.Data.RecordingFailureReason
        });
    }

    public async Task SetWaitingRoom(bool enabled)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new SetSessionWaitingRoomCommand(conn.SessionId, conn.UserId, enabled));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Failed to update waiting room.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("WaitingRoomChanged", new
        {
            waitingRoomEnabled = result.Data.WaitingRoomEnabled,
            sessionId = conn.SessionId
        });

        // Disabling waiting room auto-admits everyone still waiting.
        if (!enabled)
        {
            var waiting = Connections
                .Where(kv => kv.Value.RoomCode == conn.RoomCode && !kv.Value.IsAdmitted)
                .ToList();
            foreach (var kv in waiting)
                await PromoteFromWaitingAsync(kv.Key, kv.Value);
        }
    }

    public async Task AdmitWaiting(int userId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new AdmitWaitingParticipantCommand(conn.SessionId, conn.UserId, userId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Admit failed.");

        var waiting = Connections
            .Where(kv => kv.Value.RoomCode == conn.RoomCode && kv.Value.UserId == userId && !kv.Value.IsAdmitted)
            .ToList();
        foreach (var kv in waiting)
            await PromoteFromWaitingAsync(kv.Key, kv.Value);
    }

    public async Task DenyWaiting(int userId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new DenyWaitingParticipantCommand(conn.SessionId, conn.UserId, userId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Deny failed.");

        var targets = Connections
            .Where(kv => kv.Value.RoomCode == conn.RoomCode && kv.Value.UserId == userId && !kv.Value.IsAdmitted)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var connectionId in targets)
        {
            Connections.TryRemove(connectionId, out var removed);
            await Clients.Client(connectionId).SendAsync("JoinDenied", new { userId, reason = "Teacher denied entry." });
            if (removed is not null)
                await Groups.RemoveFromGroupAsync(connectionId, WaitingGroupName(removed.RoomCode));
        }

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
            "WaitingParticipantLeft",
            new { userId, connectionId = (string?)null });
    }

    public async Task RaiseHand()
    {
        var conn = RequireAdmitted();
        var result = await mediator.Send(new SetHandRaisedCommand(
            conn.SessionId, conn.UserId, conn.UserId, Raised: true, ActorIsTeacher: false));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Raise hand failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("HandStateChanged", new
        {
            userId = conn.UserId,
            handRaised = true,
            acknowledgedByTeacher = false
        });
    }

    public async Task LowerHand()
    {
        var conn = RequireAdmitted();
        var result = await mediator.Send(new SetHandRaisedCommand(
            conn.SessionId, conn.UserId, conn.UserId, Raised: false, ActorIsTeacher: false));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Lower hand failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("HandStateChanged", new
        {
            userId = conn.UserId,
            handRaised = false,
            acknowledgedByTeacher = false
        });
    }

    public async Task AcknowledgeHand(int userId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);

        var result = await mediator.Send(new SetHandRaisedCommand(
            conn.SessionId, conn.UserId, userId, Raised: false, ActorIsTeacher: true));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Acknowledge failed.");

        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("HandStateChanged", new
        {
            userId,
            handRaised = false,
            acknowledgedByTeacher = true
        });
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Connections.TryGetValue(Context.ConnectionId, out var current))
        {
            using var presence = await LockPresenceAsync(current.SessionId, current.UserId);
            await DisconnectRoomAsync();
        }
        await base.OnDisconnectedAsync(exception);
    }

    private async Task DisconnectRoomAsync()
    {
        if (Connections.TryRemove(Context.ConnectionId, out var conn))
        {
            if (!HasOtherConnection(conn))
                await mediator.Send(new LeaveLiveSessionCommand(conn.SessionId, conn.UserId));
            logger.LogInformation(
                "Classroom disconnect SessionId={SessionId} UserId={UserId} ConnectionId={ConnectionId}",
                conn.SessionId, conn.UserId, Context.ConnectionId);
            if (conn.IsAdmitted)
            {
                ClearMediaRequestIfUserGone(conn.RoomCode, conn.UserId);
                await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
                    "UserLeft",
                    new { userId = conn.UserId, connectionId = Context.ConnectionId });
                MaybeDropRoomState(conn.RoomCode);
            }
            else
            {
                await Clients.Group(GroupName(conn.RoomCode)).SendAsync(
                    "WaitingParticipantLeft",
                    new { userId = conn.UserId, connectionId = Context.ConnectionId });
            }
        }

    }

    private async Task PromoteFromWaitingAsync(string connectionId, RoomConnection waiting)
    {
        int? breakoutGroup = null;
        if (Breakouts.TryGetValue(waiting.RoomCode, out var bo) && bo.Active)
        {
            var sessionPeek = await db.LiveSessions.AsNoTracking()
                .FirstAsync(s => s.Id == waiting.SessionId);
            if (waiting.UserId != sessionPeek.TeacherUserId)
                breakoutGroup = AssignBreakoutGroup(bo, waiting.UserId);
        }

        Connections[connectionId] = waiting with { IsAdmitted = true, BreakoutGroup = breakoutGroup };
        await Groups.RemoveFromGroupAsync(connectionId, WaitingGroupName(waiting.RoomCode));
        await Groups.AddToGroupAsync(connectionId, GroupName(waiting.RoomCode));

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == waiting.UserId);
        var session = await db.LiveSessions
            .Include(s => s.Participants)
            .FirstAsync(s => s.Id == waiting.SessionId);
        var media = session.Participants.FirstOrDefault(p => p.UserId == waiting.UserId && p.IsPresent);

        var promoted = Connections[connectionId];
        Breakouts.TryGetValue(waiting.RoomCode, out var activeBo);
        var recipients = Connections
            .Where(kv => kv.Value.RoomCode == waiting.RoomCode
                         && kv.Value.IsAdmitted
                         && kv.Key != connectionId
                         && CanInteractInBreakout(activeBo, session.TeacherUserId, promoted, kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        if (recipients.Count > 0)
        {
            await Clients.Clients(recipients).SendAsync(
                "UserJoined",
                new
                {
                    userId = waiting.UserId,
                    fullName = user.FullName,
                    connectionId,
                    role = "Student",
                    breakoutGroup,
                    hasAudio = media?.HasAudio == true,
                    hasVideo = media?.HasVideo == true
                });
        }
        await Clients.Group(GroupName(waiting.RoomCode)).SendAsync(
            "WaitingParticipantLeft",
            new { userId = waiting.UserId, connectionId });

        await Clients.Client(connectionId).SendAsync(
            "RoomState",
            await BuildRoomStateAsync(session, waiting.UserId, admitted: true, selfConnectionId: connectionId));
        await SendChatHistoryAsync(connectionId, waiting.SessionId);

        var board = Whiteboards.GetOrAdd(waiting.RoomCode, _ => new WhiteboardRoomState());
        await Clients.Client(connectionId).SendAsync("WhiteboardState", board.ToSnapshot());

        if (SharedLibraries.TryGetValue(waiting.RoomCode, out var shared) && shared.Payload is not null)
        {
            await Clients.Client(connectionId).SendAsync("LibraryShareState", shared.Payload);
            if (shared.Playback is not null)
                await Clients.Client(connectionId).SendAsync("LibraryPlaybackState", shared.Playback);
        }
        if (ClassroomMediaShares.TryGetValue(waiting.RoomCode, out var classroomMedia) && classroomMedia.Payload is not null)
        {
            await Clients.Client(connectionId).SendAsync("ClassroomMediaStarted", classroomMedia.Payload);
            if (classroomMedia.Playback is not null)
                await Clients.Client(connectionId).SendAsync("ClassroomMediaPlaybackState", classroomMedia.Playback);
        }
    }

    private async Task<object> BuildRoomStateAsync(
        LanguageInstitute.Domain.Entities.LiveSession session,
        int userId,
        bool admitted,
        string? selfConnectionId = null)
    {
        selfConnectionId ??= Context.ConnectionId;
        var roomCode = session.RoomCode;
        Breakouts.TryGetValue(roomCode, out var breakout);
        var selfGroup = Connections.TryGetValue(selfConnectionId, out var selfConn)
            ? selfConn.BreakoutGroup
            : null;

        var presentRows = await db.LiveSessionParticipants
            .Where(p => p.LiveSessionId == session.Id && p.LeftAt == null)
            .ToListAsync();

        var handByUser = presentRows.ToDictionary(p => p.UserId, p => p.IsHandRaised);
        var mediaByUser = presentRows.ToDictionary(
            p => p.UserId,
            p => (p.HasAudio, p.HasVideo));

        var admittedPeers = Connections
            .Where(kv => kv.Value.RoomCode == roomCode
                         && kv.Value.IsAdmitted
                         && kv.Key != selfConnectionId)
            .Where(kv =>
            {
                if (!admitted) return false;
                if (selfConn is null) return true;
                return CanInteractInBreakout(breakout, session.TeacherUserId, selfConn, kv.Value);
            })
            .ToList();

        var peerUserIds = admittedPeers.Select(kv => kv.Value.UserId).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => peerUserIds.Contains(u.Id))
            .Select(u => new { u.Id, FullName = (u.FirstName + " " + u.LastName) })
            .ToListAsync();

        var peers = admitted
            ? admittedPeers
                .Select(kv =>
                {
                    var name = users.FirstOrDefault(u => u.Id == kv.Value.UserId)?.FullName
                               ?? $"User {kv.Value.UserId}";
                    mediaByUser.TryGetValue(kv.Value.UserId, out var media);
                    var pending = GetMediaRequest(roomCode, kv.Value.UserId);
                    return (object)new
                    {
                        connectionId = kv.Key,
                        userId = kv.Value.UserId,
                        fullName = name,
                        handRaised = handByUser.GetValueOrDefault(kv.Value.UserId),
                        breakoutGroup = kv.Value.BreakoutGroup,
                        hasAudio = media.HasAudio,
                        hasVideo = media.HasVideo,
                        requestedAudio = pending?.Audio == true,
                        requestedVideo = pending?.Video == true
                    };
                })
                .ToList()
            : [];

        var waiting = Connections
            .Where(kv => kv.Value.RoomCode == roomCode && !kv.Value.IsAdmitted)
            .ToList();
        var waitingUserIds = waiting.Select(kv => kv.Value.UserId).Distinct().ToList();
        var waitingUsers = await db.Users.AsNoTracking()
            .Where(u => waitingUserIds.Contains(u.Id))
            .Select(u => new { u.Id, FullName = (u.FirstName + " " + u.LastName) })
            .ToListAsync();
        var waitingParticipants = admitted && userId == session.TeacherUserId
            ? waiting
                .Select(kv => (object)new
                {
                    connectionId = kv.Key,
                    userId = kv.Value.UserId,
                    fullName = waitingUsers.FirstOrDefault(u => u.Id == kv.Value.UserId)?.FullName
                               ?? $"User {kv.Value.UserId}"
                })
                .ToList()
            : [];

        var allAdmittedCount = Connections.Count(kv =>
            kv.Value.RoomCode == roomCode && kv.Value.IsAdmitted);
        mediaByUser.TryGetValue(userId, out var selfMedia);
        var selfPending = GetMediaRequest(roomCode, userId);

        return new
        {
            sessionId = session.Id,
            session.RoomCode,
            session.TeacherUserId,
            selfConnectionId,
            selfUserId = userId,
            selfIsTeacher = userId == session.TeacherUserId
                || session.Class?.TeacherUserId == userId,
            selfHasAudio = selfMedia.HasAudio,
            selfHasVideo = selfMedia.HasVideo,
            selfRequestedAudio = selfPending?.Audio == true,
            selfRequestedVideo = selfPending?.Video == true,
            peers,
            maxParticipants = session.MaxParticipants,
            participantCount = allAdmittedCount,
            lockJoin = session.LockJoin,
            waitingRoomEnabled = session.WaitingRoomEnabled,
            awaitingAdmission = !admitted,
            selfHandRaised = admitted && handByUser.GetValueOrDefault(userId),
            waitingParticipants,
            breakoutActive = breakout?.Active == true,
            selfBreakoutGroup = selfGroup,
            recordingStatus = session.RecordingStatus.ToString(),
            recordingStartedAt = session.RecordingStartedAt,
            recordingEndedAt = session.RecordingEndedAt,
            recordingPath = session.RecordingPath,
            recordingFailureReason = session.RecordingFailureReason,
            // "off": the teacher's record button is shown disabled with the reason (Recordings__Mode).
            recordingMode = recordingOptions.Value.Current,
            tools = await BuildToolsStateAsync(session, userId, admitted)
        };
    }

    /// <summary>Most recent chat messages a newcomer (or a reconnecting client) gets on entry.</summary>
    private const int ChatHistoryTake = 300;

    /// <summary>
    /// Chat is saved per session; this sends what was said before someone (re)entered, so a newcomer
    /// sees the earlier conversation. Hidden messages keep their place without their text.
    /// </summary>
    private async Task SendChatHistoryAsync(string connectionId, int sessionId)
    {
        var recent = await db.ChatMessages.AsNoTracking()
            .Where(m => m.LiveSessionId == sessionId)
            .OrderByDescending(m => m.SentAt)
            .ThenByDescending(m => m.Id)
            .Take(ChatHistoryTake)
            .Select(m => new ChatMessageDto(
                m.Id, m.LiveSessionId, m.UserId, (m.User.FirstName + " " + m.User.LastName),
                m.IsHidden ? string.Empty : m.Body, m.SentAt, m.IsHidden))
            .ToListAsync();
        recent.Reverse();
        await Clients.Client(connectionId).SendAsync("ChatHistory", recent);
    }

    private RoomConnection RequireConnection()
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var conn))
            throw new HubException("Join a room first.");
        return conn;
    }

    private RoomConnection RequireAdmitted()
    {
        var conn = RequireConnection();
        if (!conn.IsAdmitted)
            throw new HubException("Waiting for teacher admission.");
        return conn;
    }

    private async Task EnsureTeacherAsync(int sessionId, int userId)
    {
        var session = await db.LiveSessions
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == sessionId)
            ?? throw new HubException("Session not found.");
        if (session.TeacherUserId != userId && session.Class?.TeacherUserId != userId)
            throw new HubException("Teacher only.");
    }

    /// <summary>
    /// A newer connection of the same user (SignalR reconnect, reload, second device) keeps them
    /// in the session; closing the old one must not mark their participant row as left.
    /// </summary>
    private static bool HasOtherConnection(RoomConnection conn) =>
        Connections.Values.Any(c => c.RoomCode == conn.RoomCode && c.UserId == conn.UserId);

    private static void MaybeDropRoomState(string roomCode)
    {
        var anyoneLeft = Connections.Any(kv =>
            kv.Value.RoomCode == roomCode && kv.Value.IsAdmitted);
        if (!anyoneLeft)
        {
            Whiteboards.TryRemove(roomCode, out _);
            SharedLibraries.TryRemove(roomCode, out _);
            ClassroomMediaShares.TryRemove(roomCode, out _);
            Breakouts.TryRemove(roomCode, out _);
            ClearRoomMediaRequests(roomCode);
            DropToolsState(roomCode);
        }
    }

    private static string MediaRequestKey(string roomCode, int userId)
        => $"{roomCode}:{userId}";

    private static MediaRequest? GetMediaRequest(string roomCode, int userId)
        => MediaRequests.TryGetValue(MediaRequestKey(roomCode, userId), out var request)
            ? request
            : null;

    private static void ClearMediaRequest(string roomCode, int userId)
        => MediaRequests.TryRemove(MediaRequestKey(roomCode, userId), out _);

    private static void ClearMediaRequestIfUserGone(string roomCode, int userId)
    {
        var stillPresent = Connections.Any(kv =>
            kv.Value.RoomCode == roomCode && kv.Value.UserId == userId && kv.Value.IsAdmitted);
        if (!stillPresent)
            ClearMediaRequest(roomCode, userId);
    }

    private static void ClearRoomMediaRequests(string roomCode)
    {
        var prefix = roomCode + ":";
        foreach (var key in MediaRequests.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
                MediaRequests.TryRemove(key, out _);
        }
    }

    private async Task PushPersonalizedRoomStateAsync(
        LanguageInstitute.Domain.Entities.LiveSession session)
    {
        var roomCode = session.RoomCode;
        var targets = Connections
            .Where(kv => kv.Value.RoomCode == roomCode && kv.Value.IsAdmitted)
            .ToList();
        foreach (var kv in targets)
        {
            await Clients.Client(kv.Key).SendAsync(
                "RoomState",
                await BuildRoomStateAsync(
                    session, kv.Value.UserId, admitted: true, selfConnectionId: kv.Key));
        }
    }

    private static object BuildBreakoutPayload(BreakoutRoomState state)
    {
        lock (state.Gate)
        {
            return new
            {
                active = state.Active,
                groupCount = state.GroupCount,
                endsAtUtc = state.EndsAtUtc,
                task = state.Task,
                words = state.Words.ToArray(),
                helpGroups = state.HelpGroups.OrderBy(g => g).ToArray(),
                teacherFocusGroup = state.TeacherFocusGroup,
                teacherBroadcast = state.TeacherBroadcast,
                lastMessage = state.LastMessage,
                groups = state.Assignments
                    .GroupBy(kv => kv.Value)
                    .OrderBy(g => g.Key)
                    .Select(g => new
                    {
                        group = g.Key,
                        userIds = g.Select(x => x.Key).OrderBy(id => id).ToArray()
                    })
                    .ToList()
            };
        }
    }

    private static int AssignBreakoutGroup(BreakoutRoomState state, int userId)
    {
        lock (state.Gate)
        {
            if (state.Assignments.TryGetValue(userId, out var existing))
                return existing;

            // Late joiners go to the smallest group.
            var group = Enumerable.Range(1, Math.Max(2, state.GroupCount))
                .OrderBy(g => state.Assignments.Count(kv => kv.Value == g))
                .ThenBy(g => g)
                .First();
            state.Assignments[userId] = group;
            return group;
        }
    }

    private static bool CanInteractInBreakout(
        BreakoutRoomState? breakout,
        int teacherUserId,
        RoomConnection from,
        RoomConnection to)
    {
        if (breakout is null || !breakout.Active)
            return true;
        if (from.UserId == teacherUserId || to.UserId == teacherUserId)
            return true;
        return from.BreakoutGroup is int fg
               && to.BreakoutGroup is int tg
               && fg == tg;
    }

    private static string? ReadOpType(object ops)
    {
        if (ops is JsonElement el && el.ValueKind == JsonValueKind.Object
            && el.TryGetProperty("type", out var typeProp))
            return typeProp.GetString();

        if (ops is IDictionary<string, object> dict
            && dict.TryGetValue("type", out var typeObj))
            return typeObj?.ToString();

        try
        {
            var json = JsonSerializer.SerializeToElement(ops);
            if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty("type", out var t))
                return t.GetString();
        }
        catch
        {
            // ignore
        }

        return null;
    }

    internal static string GroupName(string roomCode) => $"room-{roomCode}";
    private static string WaitingGroupName(string roomCode) => $"room-{roomCode}-waiting";

    private sealed record RoomConnection(
        int SessionId,
        int UserId,
        string RoomCode,
        bool IsAdmitted,
        int? BreakoutGroup = null);

    private sealed record MediaRequest(bool Audio, bool Video);

    /// <summary>P080 — student groups; teacher stays ungrouped (sees all). v2 adds timer, task card, help flags and focus.</summary>
    private sealed class BreakoutRoomState
    {
        public object Gate { get; } = new();
        public bool Active { get; set; }
        public Dictionary<int, int> Assignments { get; } = new();
        public int GroupCount { get; set; } = 2;
        public DateTime? EndsAtUtc { get; set; }
        public string? Task { get; set; }
        public List<string> Words { get; set; } = [];
        public HashSet<int> HelpGroups { get; } = [];
        public int? TeacherFocusGroup { get; set; }
        /// <summary>Teacher talks to every group at once from the overview; every student hears the teacher.</summary>
        public bool TeacherBroadcast { get; set; }
        public object? LastMessage { get; set; }
    }

    /// <summary>How a shared file reaches the class: every browser loads it, or the media bot plays it into the LiveKit room.</summary>
    private static class SharedMediaDelivery
    {
        public const string Client = "client";
        public const string Server = "server";
    }

    private static bool IsServerPlayback(SharedLibraryState? state) =>
        state?.Payload is SharedMediaPayload { Delivery: SharedMediaDelivery.Server };

    /// <summary>
    /// A library file on a room's stage (synced playback or handed to everyone). With <c>Delivery</c> "server" the
    /// browsers show the media bot's stream instead of loading the file; <c>DurationSec</c> sizes the teacher's seek bar.
    /// </summary>
    private sealed record SharedMediaPayload(
        int Id, string Title, string FilePath, string MimeType, string MediaType, string PlaybackStatus, int SharedByUserId,
        string Delivery = SharedMediaDelivery.Client, double? DurationSec = null, bool? HasVideo = null)
    {
        public static SharedMediaPayload From(LanguageInstitute.Domain.Entities.LibraryItem item, int sharedByUserId) => new(
            item.Id, item.Title, item.FilePath, item.MimeType, item.MediaType.ToString(), item.PlaybackStatus.ToString(), sharedByUserId);
    }

    /// <summary>
    /// The server finished making a file playable on every device: rooms showing it keep the new status,
    /// so people who join later load the right source.
    /// </summary>
    public static void MarkPlaybackStatus(int libraryItemId, string status)
    {
        foreach (var state in SharedLibraries.Values.Concat(ClassroomMediaShares.Values))
            state.Update(libraryItemId, p => p is SharedMediaPayload m ? m with { PlaybackStatus = status } : p);
    }

    /// <summary>P076 — in-memory shared library item for the live room.</summary>
    private sealed class SharedLibraryState(object? payload = null, int? itemId = null)
    {
        private readonly object _gate = new();
        private object? _payload = payload;
        private int? _itemId = itemId;
        private string? _action;
        /// <summary>A seek keeps whatever play/pause was before it.</summary>
        private bool _playing;
        private double _position;
        private long _revision;
        private DateTime _setAtUtc;

        /// <summary>Library item on screen, so removing the file can stop it.</summary>
        public int? ItemId
        {
            get
            {
                lock (_gate) return _itemId;
            }
        }

        public object? Payload
        {
            get
            {
                lock (_gate) return _payload;
            }
        }

        /// <summary>Replace the payload of <paramref name="itemId"/> (e.g. its playable copy became ready).</summary>
        public void Update(int itemId, Func<object, object> update)
        {
            lock (_gate)
            {
                if (_itemId == itemId && _payload is not null)
                    _payload = update(_payload);
            }
        }

        public void Set(object payload, int itemId)
        {
            lock (_gate)
            {
                _payload = payload;
                _itemId = itemId;
                _action = null;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _payload = null;
                _itemId = null;
                _action = null;
            }
        }

        /// <summary>
        /// Last play/pause/seek. While playing, the position is advanced by the time since it was set,
        /// so someone joining (or reconnecting) mid-play starts at the same moment as everyone else.
        /// </summary>
        public object? Playback
        {
            get
            {
                lock (_gate)
                {
                    if (_action is null)
                        return null;
                    var position = _playing
                        ? _position + (DateTime.UtcNow - _setAtUtc).TotalSeconds
                        : _position;
                    return new { action = _action, position, revision = _revision, playing = _playing };
                }
            }
        }

        public void SetPlayback(string action, double position, long revision)
        {
            lock (_gate)
            {
                _playing = action switch { "play" => true, "pause" => false, _ => _playing };
                _action = action;
                _position = position;
                _revision = revision;
                _setAtUtc = DateTime.UtcNow;
            }
        }
    }

    /// <summary>P075 — in-memory room whiteboard with seq for stable multi-client sync.</summary>
    private sealed class WhiteboardRoomState
    {
        private const int MaxStrokes = 3000;
        private readonly object _gate = new();
        private long _seq;
        private string _text = "";
        private readonly List<object> _strokes = new();

        public object Append(object ops, string? type)
        {
            lock (_gate)
            {
                _seq++;
                var stamped = Stamp(ops, _seq);
                if (string.Equals(type, "text", StringComparison.OrdinalIgnoreCase))
                {
                    _text = ReadStringProp(ops, "data") ?? _text;
                }
                else if (string.Equals(type, "stroke", StringComparison.OrdinalIgnoreCase))
                {
                    _strokes.Add(stamped);
                    if (_strokes.Count > MaxStrokes)
                        _strokes.RemoveRange(0, _strokes.Count - MaxStrokes);
                }

                return stamped;
            }
        }

        public object Clear()
        {
            lock (_gate)
            {
                _seq++;
                _text = "";
                _strokes.Clear();
                return new { type = "clear", seq = _seq };
            }
        }

        public object ToSnapshot()
        {
            lock (_gate)
            {
                return new
                {
                    seq = _seq,
                    text = _text,
                    strokes = _strokes.ToList()
                };
            }
        }

        private static object Stamp(object ops, long seq)
        {
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ops));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new { type = "unknown", seq };

            var map = new Dictionary<string, object?> { ["seq"] = seq };
            foreach (var prop in root.EnumerateObject())
            {
                map[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.Number => prop.Value.TryGetInt64(out var l) ? l : prop.Value.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.Null => null,
                    _ => JsonSerializer.Deserialize<object>(prop.Value.GetRawText())
                };
            }

            return map;
        }

        private static string? ReadStringProp(object ops, string name)
        {
            try
            {
                var json = JsonSerializer.SerializeToElement(ops);
                if (json.ValueKind == JsonValueKind.Object
                    && json.TryGetProperty(name, out var p)
                    && p.ValueKind == JsonValueKind.String)
                    return p.GetString();
            }
            catch
            {
                // ignore
            }

            return null;
        }
    }
}
