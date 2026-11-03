using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>
/// Closes live rooms the teacher left open after the class time was over (tab closed, connection lost),
/// so dashboards stop showing them as open classes and nobody can join them days later.
/// </summary>
public static class LiveSessionAutoClose
{
    /// <summary>Overtime allowed after the occurrence's scheduled end before the room is closed.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(15);

    /// <summary>Safety net for a session with no linked occurrence (older data).</summary>
    public static readonly TimeSpan MaxUnlinkedDuration = TimeSpan.FromHours(4);

    public sealed record ClosedSession(int Id, string RoomCode);

    public static async Task<List<ClosedSession>> ApplyAsync(
        IUnitOfWork db,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        IRecordingFileStore? recordings = null)
    {
        var open = await db.LiveSessions
            .Include(s => s.Participants)
            .Where(s => s.Status == LiveSessionStatus.Open)
            .ToListAsync(cancellationToken);
        if (open.Count == 0)
            return [];

        var ids = open.Select(s => s.Id).ToList();
        var endsBySession = await db.ClassSessionOccurrences
            .Where(o => o.LiveSessionId != null && ids.Contains(o.LiveSessionId.Value))
            .Select(o => new { SessionId = o.LiveSessionId!.Value, o.EndsAtUtc })
            .ToListAsync(cancellationToken);
        var endOf = endsBySession
            .GroupBy(x => x.SessionId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.EndsAtUtc));

        var closed = new List<ClosedSession>();
        foreach (var session in open)
        {
            var stale = endOf.TryGetValue(session.Id, out var endsAt)
                ? endsAt + Grace <= nowUtc
                : session.StartedAt + MaxUnlinkedDuration <= nowUtc;
            if (!stale)
                continue;

            if (recordings is not null)
                await SessionRecordings.FinishOpenAsync(db, recordings, session, "Recorded until the class was closed.", null, cancellationToken);
            session.Close();
            foreach (var p in session.Participants.Where(p => p.IsPresent))
                p.Leave();
            closed.Add(new ClosedSession(session.Id, session.RoomCode));
        }

        if (closed.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
        return closed;
    }

    /// <summary>
    /// A recording with no new part for this long has lost its recorder: the browser sends a part every few
    /// seconds and retries one for about two minutes before stopping on its own (useClassRecorder).
    /// </summary>
    public static readonly TimeSpan RecorderSilence = TimeSpan.FromMinutes(3);

    public sealed record EndedRecording(string RoomCode, LiveSessionDto Session);

    /// <summary>
    /// Ends recordings whose recorder went away without stopping (tab closed, browser crashed, connection lost),
    /// keeping what reached the server, so the room stops showing "recording" long before the class ends.
    /// </summary>
    public static async Task<List<EndedRecording>> FinishSilentRecordingsAsync(
        IUnitOfWork db,
        IRecordingFileStore recordings,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var cutoff = nowUtc - RecorderSilence;
        var sessionIds = await db.SessionRecordings
            .Where(r => r.Status == RecordingStatus.Pending && (r.UpdatedAt ?? r.StartedAt) <= cutoff)
            .Select(r => r.LiveSessionId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (sessionIds.Count == 0)
            return [];

        var sessions = await db.LiveSessions
            .Include(s => s.Class)
            .Include(s => s.Teacher)
            .Include(s => s.Participants)
            .Where(s => sessionIds.Contains(s.Id))
            .ToListAsync(cancellationToken);
        var ended = new List<EndedRecording>();
        foreach (var session in sessions)
        {
            if (await SessionRecordings.FinishOpenAsync(db, recordings, session,
                    "The recorder stopped sending (the teacher left or lost the connection).", null, cancellationToken))
                ended.Add(new EndedRecording(session.RoomCode, LiveSessionMaps.ToDto(session)));
        }

        if (ended.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
        return ended;
    }
}
