using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

/// <summary>Who may record or watch class recordings, and closing recordings whose recorder went away.</summary>
internal static class SessionRecordings
{
    /// <summary>The teacher who opened the session or the class's teacher (the room's moderator).</summary>
    public static bool IsTeacher(LiveSession session, int userId) =>
        session.TeacherUserId == userId || session.Class?.TeacherUserId == userId;

    /// <summary>Recordings show students' faces and voices: the class teacher and the institute's management only.</summary>
    public static async Task<bool> CanWatchAsync(IUnitOfWork db, LiveSession session, int userId, CancellationToken ct)
    {
        if (IsTeacher(session, userId))
            return true;
        var role = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Role!.Name)
            .FirstOrDefaultAsync(ct);
        return RoleNames.HasDirectorAccess(role);
    }

    public static SessionRecordingDto ToDto(SessionRecording r) => new(
        r.Id, r.LiveSessionId, r.StartedAt, r.EndedAt, r.Status.ToString(), r.MimeType,
        r.SizeBytes, r.DurationSeconds, r.FailureReason);

    /// <summary>
    /// Ends recordings still open for the session with what reached the server, and moves the session's own
    /// recording state on from Pending. True when there was at least one (the caller saves).
    /// </summary>
    public static async Task<bool> FinishOpenAsync(
        IUnitOfWork db,
        IRecordingFileStore files,
        LiveSession session,
        string reason,
        int? currentUserId,
        CancellationToken ct)
    {
        var open = await db.SessionRecordings
            .Where(r => r.LiveSessionId == session.Id && r.Status == RecordingStatus.Pending)
            .ToListAsync(ct);
        if (open.Count == 0)
            return false;

        foreach (var r in open)
            r.FinishAbandoned(files.Length(r.FilePath), reason, currentUserId);

        if (session.RecordingStatus == RecordingStatus.Pending)
        {
            var kept = open.LastOrDefault(r => r.Status == RecordingStatus.Available);
            if (kept is not null)
                session.CompleteRecording(kept.FilePath, currentUserId);
            else
                session.FailRecording(reason, currentUserId);
        }
        return true;
    }
}
