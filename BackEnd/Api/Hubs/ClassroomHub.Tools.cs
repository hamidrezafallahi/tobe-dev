using System.Collections.Concurrent;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Classroom;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api.Hubs;

/// <summary>
/// Teaching tools of the redesigned classroom: lesson agenda, classroom signals (reactions), talk-time balance,
/// pinned vocabulary, live captions, breakout timer/task/help, quick polls, class timer, spotlight and screen share.
/// Room-scoped state is in memory (like the whiteboard); agenda, words and talk time are persisted.
/// </summary>
public partial class ClassroomHub
{
    private static readonly ConcurrentDictionary<string, ToolsRoomState> Tools = new();
    private static readonly string[] ReactionKinds = ["got", "repeat", "slower", "question", "bravo"];

    // ─── Agenda ────────────────────────────────────────────────────────────

    /// <summary>Teacher moves the class to an agenda step (null = lesson not started yet).</summary>
    public async Task SetAgendaStep(int? index)
    {
        var conn = RequireAdmitted();
        var result = await Mediator.Send(new SetAgendaStepCommand(conn.SessionId, conn.UserId, index));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Agenda step failed.");
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("AgendaChanged", result.Data);
    }

    /// <summary>REST agenda edits reuse this to reach everyone in the room.</summary>
    public static Task BroadcastAgendaAsync(IHubContext<ClassroomHub> hub, string roomCode, object agenda)
        => hub.Clients.Group(GroupName(roomCode)).SendAsync("AgendaChanged", agenda);

    /// <summary>The teacher ended the session (REST close): clients leave and open the summary.</summary>
    public static Task BroadcastSessionEndedAsync(IHubContext<ClassroomHub> hub, string roomCode, int sessionId)
        => Task.WhenAll(
            hub.Clients.Group(GroupName(roomCode)).SendAsync("SessionEnded", new { sessionId }),
            hub.Clients.Group(WaitingGroupName(roomCode)).SendAsync("SessionEnded", new { sessionId }));

    /// <summary>A recording started or ended (REST): the room's "recording" chip follows.</summary>
    public static Task BroadcastRecordingChangedAsync(IHubContext<ClassroomHub> hub, string roomCode, LiveSessionDto session)
        => hub.Clients.Group(GroupName(roomCode)).SendAsync("RecordingChanged", new
        {
            recordingStatus = session.RecordingStatus,
            recordingStartedAt = session.RecordingStartedAt,
            recordingEndedAt = session.RecordingEndedAt,
            recordingPath = session.RecordingPath,
            recordingFailureReason = session.RecordingFailureReason
        });

    /// <summary>The class files changed (REST upload or removal): everyone reloads the Files panel.</summary>
    public static Task BroadcastFilesChangedAsync(IHubContext<ClassroomHub> hub, string roomCode)
        => hub.Clients.Group(GroupName(roomCode)).SendAsync("ClassFilesChanged");

    /// <summary>A removed file must not keep playing or showing for the room.</summary>
    public static async Task StopRemovedFileAsync(
        IHubContext<ClassroomHub> hub, string roomCode, int sessionId, int libraryItemId, IServerMediaPlayer? serverMedia = null)
    {
        if (ClassroomMediaShares.TryGetValue(roomCode, out var media) && media.ItemId == libraryItemId)
        {
            ClassroomMediaShares.TryRemove(roomCode, out _);
            if (serverMedia is not null && IsServerPlayback(media))
                await serverMedia.StopAsync(sessionId, CancellationToken.None);
            await hub.Clients.Group(GroupName(roomCode)).SendAsync("ClassroomMediaStopped");
        }
        if (SharedLibraries.TryGetValue(roomCode, out var shared) && shared.ItemId == libraryItemId)
        {
            shared.Clear();
            await hub.Clients.Group(GroupName(roomCode)).SendAsync("LibraryShareCleared", new { sessionId });
        }
    }

    // ─── Classroom signals ─────────────────────────────────────────────────

    /// <summary>"Got it", "Repeat", "Slower", "Question", "Bravo" — one signal per person every 2 seconds.</summary>
    public async Task SendReaction(string kind)
    {
        var conn = RequireAdmitted();
        var normalized = (kind ?? string.Empty).Trim().ToLowerInvariant();
        if (!ReactionKinds.Contains(normalized))
            throw new HubException("Unknown reaction.");

        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        var now = DateTime.UtcNow;
        lock (tools.Gate)
        {
            if (tools.LastReactionAt.TryGetValue(conn.UserId, out var last) && (now - last).TotalSeconds < 2)
                return;
            tools.LastReactionAt[conn.UserId] = now;
        }

        var name = await Db.Users.AsNoTracking().Where(u => u.Id == conn.UserId).Select(u => (u.FirstName + " " + u.LastName)).FirstOrDefaultAsync();
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("Reaction", new
        {
            userId = conn.UserId,
            fullName = name ?? $"User {conn.UserId}",
            kind = normalized,
            at = now
        });
    }

    // ─── Talk-time balance ─────────────────────────────────────────────────

    /// <summary>Client reports seconds it spoke since the last report (measured from its own mic level).</summary>
    public async Task ReportTalkTime(int seconds)
    {
        var conn = RequireAdmitted();
        if (seconds <= 0)
            return;
        var result = await Mediator.Send(new AddTalkTimeCommand(conn.SessionId, conn.UserId, seconds));
        if (!result.IsSuccess || result.Data is null)
            return;

        var teacherId = await TeacherIdAsync(conn.SessionId);
        var targets = Connections
            .Where(kv => kv.Value.RoomCode == conn.RoomCode
                         && kv.Value.IsAdmitted
                         && (kv.Value.UserId == teacherId || kv.Key == Context.ConnectionId))
            .Select(kv => kv.Key)
            .ToList();
        if (targets.Count > 0)
            await Clients.Clients(targets).SendAsync("TalkTimeUpdated", result.Data);
    }

    // ─── Vocabulary pins ───────────────────────────────────────────────────

    public async Task PinWord(string word, string? ipa, string? partOfSpeech, string? meaning, string? example)
    {
        var conn = RequireAdmitted();
        await PinWordAsync(conn, new PinSessionWordCommand(
            conn.SessionId, conn.UserId, word, ipa, partOfSpeech, meaning, example));
    }

    public async Task PinWordInLanguage(string word, string? ipa, string? partOfSpeech, string? meaning, string? example, int languageId)
    {
        var conn = RequireAdmitted();
        await PinWordAsync(conn, new PinSessionWordCommand(
            conn.SessionId, conn.UserId, word, ipa, partOfSpeech, meaning, example, LanguageId: languageId));
    }

    /// <summary>Pins a word from the word list (found with the pin search) with its saved details.</summary>
    public async Task PinBankWord(int vocabularyWordId)
    {
        var conn = RequireAdmitted();
        await PinWordAsync(conn, new PinSessionWordCommand(
            conn.SessionId, conn.UserId, string.Empty, null, null, null, null, vocabularyWordId));
    }

    private async Task PinWordAsync(RoomConnection conn, PinSessionWordCommand command)
    {
        var result = await Mediator.Send(command);
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Pin failed.");
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("WordPinned", new
        {
            word = result.Data.Word,
            autoSavedForUserIds = result.Data.AutoSavedForUserIds
        });
    }

    public async Task UnpinWord(int vocabularyItemId)
    {
        var conn = RequireAdmitted();
        var result = await Mediator.Send(new UnpinSessionWordCommand(conn.SessionId, conn.UserId, vocabularyItemId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Unpin failed.");
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("WordUnpinned", new { id = vocabularyItemId });
    }

    // ─── Grammar pins ──────────────────────────────────────────────────────

    /// <summary>Pins a saved grammar lesson for the room (card in chat and in the Grammar panel).</summary>
    public async Task PinGrammar(int grammarLessonId)
    {
        var conn = RequireAdmitted();
        var result = await Mediator.Send(new PinSessionGrammarCommand(conn.SessionId, conn.UserId, grammarLessonId));
        if (!result.IsSuccess || result.Data is null)
            throw new HubException(result.Error ?? "Pin failed.");
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("GrammarPinned", new
        {
            grammar = result.Data.Grammar,
            autoSavedForUserIds = result.Data.AutoSavedForUserIds
        });
    }

    public async Task UnpinGrammar(int grammarItemId)
    {
        var conn = RequireAdmitted();
        var result = await Mediator.Send(new UnpinSessionGrammarCommand(conn.SessionId, conn.UserId, grammarItemId));
        if (!result.IsSuccess)
            throw new HubException(result.Error ?? "Unpin failed.");
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("GrammarUnpinned", new { id = grammarItemId });
    }

    // ─── Live captions ─────────────────────────────────────────────────────

    /// <summary>Teacher's browser speech recognition sends caption lines; others show them if captions are on.</summary>
    public async Task SendCaption(string text, bool isFinal)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var line = (text ?? string.Empty).Trim();
        if (line.Length == 0)
            return;
        if (line.Length > 300)
            line = line[^300..];
        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        string? name;
        lock (tools.Gate) name = tools.CaptionSpeakerName;
        if (name is null)
        {
            name = await Db.Users.AsNoTracking().Where(u => u.Id == conn.UserId).Select(u => (u.FirstName + " " + u.LastName)).FirstOrDefaultAsync();
            lock (tools.Gate) tools.CaptionSpeakerName = name;
        }
        await Clients.OthersInGroup(GroupName(conn.RoomCode)).SendAsync("Caption", new
        {
            userId = conn.UserId,
            fullName = name,
            text = line,
            isFinal
        });
    }

    // ─── Breakouts v2 ──────────────────────────────────────────────────────

    public async Task ExtendBreakout(int minutes)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
        {
            var from = state.EndsAtUtc is DateTime ends && ends > DateTime.UtcNow ? ends : DateTime.UtcNow;
            state.EndsAtUtc = from.AddMinutes(Math.Clamp(minutes, 1, 30));
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    public async Task BroadcastToBreakouts(string message)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var text = (message ?? string.Empty).Trim();
        if (text.Length == 0)
            return;
        if (text.Length > 300)
            text = text[..300];
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
            state.LastMessage = new { text, at = DateTime.UtcNow, fromUserId = conn.UserId };
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    /// <summary>Student flags that their group needs the teacher (toggle).</summary>
    public async Task CallTeacher()
    {
        var conn = RequireAdmitted();
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
        {
            if (!state.Assignments.TryGetValue(conn.UserId, out var group))
                throw new HubException("You are not in a group.");
            if (!state.HelpGroups.Add(group))
                state.HelpGroups.Remove(group);
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    public async Task ClearBreakoutHelp(int group)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
            state.HelpGroups.Remove(group);
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    /// <summary>Teacher hops into one group (null = back to overview). Clients route the teacher's audio to that group.</summary>
    public async Task SetTeacherBreakoutFocus(int? group)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
        {
            if (group is int g && (g < 1 || g > state.GroupCount))
                throw new HubException("Unknown group.");
            state.TeacherFocusGroup = group;
            if (group is int joined)
            {
                state.HelpGroups.Remove(joined);
                state.TeacherBroadcast = false;
            }
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    /// <summary>
    /// Teacher speaks to all groups at once without entering one (on = every student hears the teacher;
    /// the groups keep hearing only themselves). Joining a group ends it.
    /// </summary>
    public async Task SetTeacherBreakoutBroadcast(bool on)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var state = ActiveBreakout(conn.RoomCode);
        lock (state.Gate)
        {
            state.TeacherBroadcast = on;
            if (on)
                state.TeacherFocusGroup = null;
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("BreakoutChanged", BuildBreakoutPayload(state));
    }

    // ─── Quick poll / comprehension check ──────────────────────────────────

    public async Task StartPoll(string question, string[] options, bool anonymous)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var q = (question ?? string.Empty).Trim();
        var opts = (options ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim())
            .Select(o => o.Length > 80 ? o[..80] : o)
            .Take(6)
            .ToList();
        if (q.Length == 0 || q.Length > 300)
            throw new HubException("Question is required (max 300 characters).");
        if (opts.Count < 2)
            throw new HubException("A poll needs at least two options.");

        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        lock (tools.Gate)
        {
            tools.TeacherUserId = conn.UserId;
            tools.Poll = new PollState
            {
                Id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Question = q,
                Options = opts,
                Anonymous = anonymous,
                Open = true,
                Revealed = false,
                StartedAt = DateTime.UtcNow
            };
        }
        await PushPollAsync(conn.RoomCode);
    }

    public async Task VotePoll(int optionIndex)
    {
        var conn = RequireAdmitted();
        if (!Tools.TryGetValue(conn.RoomCode, out var tools))
            throw new HubException("No poll is running.");
        lock (tools.Gate)
        {
            var poll = tools.Poll ?? throw new HubException("No poll is running.");
            if (!poll.Open)
                throw new HubException("The poll is closed.");
            if (optionIndex < 0 || optionIndex >= poll.Options.Count)
                throw new HubException("Unknown option.");
            if (conn.UserId == tools.TeacherUserId)
                throw new HubException("The teacher does not vote.");
            poll.Votes[conn.UserId] = optionIndex;
        }
        await PushPollAsync(conn.RoomCode);
    }

    /// <summary>Close voting; reveal=true shows the results to students as well.</summary>
    public async Task EndPoll(bool reveal)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        if (!Tools.TryGetValue(conn.RoomCode, out var tools))
            return;
        lock (tools.Gate)
        {
            if (tools.Poll is null)
                return;
            tools.Poll.Open = false;
            tools.Poll.Revealed = reveal;
        }
        await PushPollAsync(conn.RoomCode);
    }

    public async Task ClearPoll()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        if (Tools.TryGetValue(conn.RoomCode, out var tools))
            lock (tools.Gate) tools.Poll = null;
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("PollChanged", (object?)null);
    }

    // ─── Class timer ───────────────────────────────────────────────────────

    public async Task StartTimer(int seconds, string? label)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var duration = Math.Clamp(seconds, 10, 60 * 60);
        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        object payload;
        lock (tools.Gate)
        {
            tools.Timer = new TimerState(
                DateTime.UtcNow.AddSeconds(duration),
                duration,
                string.IsNullOrWhiteSpace(label) ? null : label.Trim()[..Math.Min(label.Trim().Length, 80)]);
            payload = TimerPayload(tools.Timer)!;
        }
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("TimerChanged", payload);
    }

    public async Task StopTimer()
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        if (Tools.TryGetValue(conn.RoomCode, out var tools))
            lock (tools.Gate) tools.Timer = null;
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("TimerChanged", (object?)null);
    }

    // ─── Spotlight & screen share ──────────────────────────────────────────

    /// <summary>Teacher pins one participant on everyone's stage (null = automatic layout).</summary>
    public async Task SetSpotlight(int? userId)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        lock (tools.Gate) tools.SpotlightUserId = userId;
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("SpotlightChanged", new { userId });
    }

    /// <summary>
    /// Teacher announces that their video track is now the screen (the track itself is swapped client-side,
    /// so no renegotiation is needed). Everyone focuses the shared screen.
    /// </summary>
    public async Task SetScreenShare(bool active)
    {
        var conn = RequireAdmitted();
        await EnsureTeacherAsync(conn.SessionId, conn.UserId);
        var tools = Tools.GetOrAdd(conn.RoomCode, _ => new ToolsRoomState());
        lock (tools.Gate) tools.ScreenShareUserId = active ? conn.UserId : null;
        await Clients.Group(GroupName(conn.RoomCode)).SendAsync("ScreenShareChanged", new
        {
            userId = conn.UserId,
            active
        });
    }

    // ─── State for joiners ─────────────────────────────────────────────────

    private async Task<object?> BuildToolsStateAsync(
        LanguageInstitute.Domain.Entities.LiveSession session,
        int userId,
        bool admitted)
    {
        if (!admitted)
            return null;

        var agendaItems = await Db.LiveSessionAgendaItems.AsNoTracking()
            .Where(a => a.LiveSessionId == session.Id)
            .OrderBy(a => a.SortOrder)
            .Select(a => new { a.Id, a.SortOrder, a.Title, a.Minutes })
            .ToListAsync();
        var isTeacher = userId == session.TeacherUserId || session.Class?.TeacherUserId == userId;

        Dictionary<int, int>? talk = null;
        if (isTeacher)
        {
            talk = (await Db.LiveSessionParticipants.AsNoTracking()
                    .Where(p => p.LiveSessionId == session.Id)
                    .Select(p => new { p.UserId, p.TalkSeconds })
                    .ToListAsync())
                .GroupBy(p => p.UserId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.TalkSeconds));
        }
        else
        {
            var mine = await Db.LiveSessionParticipants.AsNoTracking()
                .Where(p => p.LiveSessionId == session.Id && p.UserId == userId)
                .SumAsync(p => p.TalkSeconds);
            talk = new Dictionary<int, int> { [userId] = mine };
        }

        Tools.TryGetValue(session.RoomCode, out var tools);
        object? poll = null;
        object? timer = null;
        int? spotlight = null;
        int? screenShare = null;
        if (tools is not null)
        {
            lock (tools.Gate)
            {
                poll = tools.Poll is null ? null : PollPayload(tools.Poll, isTeacher, userId);
                timer = TimerPayload(tools.Timer);
                spotlight = tools.SpotlightUserId;
                screenShare = tools.ScreenShareUserId;
            }
        }

        return new
        {
            agenda = new
            {
                sessionId = session.Id,
                topic = session.Topic,
                steps = agendaItems.Select(a => new { id = a.Id, sortOrder = a.SortOrder, title = a.Title, minutes = a.Minutes }),
                currentIndex = session.CurrentAgendaIndex,
                stepStartedAt = session.AgendaStepStartedAt
            },
            poll,
            timer,
            spotlightUserId = spotlight,
            screenShareUserId = screenShare,
            talkSeconds = talk
        };
    }

    private async Task PushPollAsync(string roomCode)
    {
        if (!Tools.TryGetValue(roomCode, out var tools))
            return;
        var targets = Connections.Where(kv => kv.Value.RoomCode == roomCode && kv.Value.IsAdmitted).ToList();
        foreach (var kv in targets)
        {
            object? payload;
            lock (tools.Gate)
                payload = tools.Poll is null ? null : PollPayload(tools.Poll, kv.Value.UserId == tools.TeacherUserId, kv.Value.UserId);
            await Clients.Client(kv.Key).SendAsync("PollChanged", payload);
        }
    }

    private object PollPayload(PollState poll, bool forTeacher, int userId)
    {
        var showCounts = forTeacher || poll.Revealed;
        var counts = Enumerable.Range(0, poll.Options.Count)
            .Select(i => poll.Votes.Count(v => v.Value == i))
            .ToArray();
        var voterIds = forTeacher && !poll.Anonymous
            ? Enumerable.Range(0, poll.Options.Count)
                .Select(i => poll.Votes.Where(v => v.Value == i).Select(v => v.Key).ToArray())
                .ToArray()
            : null;
        return new
        {
            id = poll.Id,
            question = poll.Question,
            options = poll.Options,
            anonymous = poll.Anonymous,
            open = poll.Open,
            revealed = poll.Revealed,
            totalVotes = poll.Votes.Count,
            counts = showCounts ? counts : null,
            voterIds,
            myVote = poll.Votes.TryGetValue(userId, out var mine) ? mine : (int?)null,
            startedAt = poll.StartedAt
        };
    }

    private static object? TimerPayload(TimerState? timer) =>
        timer is null
            ? null
            : new { endsAtUtc = timer.EndsAtUtc, durationSeconds = timer.DurationSeconds, label = timer.Label };

    private BreakoutRoomState ActiveBreakout(string roomCode)
    {
        if (!Breakouts.TryGetValue(roomCode, out var state) || !state.Active)
            throw new HubException("Breakout is not active.");
        return state;
    }

    private async Task<int> TeacherIdAsync(int sessionId) =>
        await Db.LiveSessions.AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => s.TeacherUserId)
            .FirstOrDefaultAsync();

    private static void DropToolsState(string roomCode) => Tools.TryRemove(roomCode, out _);

    private sealed class ToolsRoomState
    {
        public object Gate { get; } = new();
        public int? TeacherUserId { get; set; }
        public PollState? Poll { get; set; }
        public TimerState? Timer { get; set; }
        public int? SpotlightUserId { get; set; }
        public int? ScreenShareUserId { get; set; }
        public string? CaptionSpeakerName { get; set; }
        public Dictionary<int, DateTime> LastReactionAt { get; } = new();
    }

    private sealed class PollState
    {
        public long Id { get; init; }
        public string Question { get; init; } = string.Empty;
        public List<string> Options { get; init; } = [];
        public bool Anonymous { get; init; }
        public bool Open { get; set; }
        public bool Revealed { get; set; }
        public DateTime StartedAt { get; init; }
        public Dictionary<int, int> Votes { get; } = new();
    }

    private sealed record TimerState(DateTime EndsAtUtc, int DurationSeconds, string? Label);
}
