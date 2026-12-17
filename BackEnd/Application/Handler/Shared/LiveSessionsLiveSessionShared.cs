using System.Collections.Concurrent;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.LiveSessions;

internal static class LiveSessionMaps
{
    public static LiveSessionDto ToDto(LiveSession session, int? occurrenceId = null) => new(
        session.Id,
        session.ClassId,
        session.Class.Title,
        session.TeacherUserId,
        (session.Teacher.FirstName + " " + session.Teacher.LastName),
        session.Status.ToString(),
        session.StartedAt,
        session.EndedAt,
        session.MaxParticipants,
        session.RoomCode,
        session.Participants.Count(p => p.IsPresent),
        session.LockJoin,
        session.WaitingRoomEnabled,
        occurrenceId,
        session.RecordingStatus.ToString(),
        session.RecordingStartedAt,
        session.RecordingEndedAt,
        session.RecordingPath,
        session.RecordingFailureReason);
}

/// <summary>P077 — simple sliding-window chat anti-spam (per session + user).</summary>

internal static class ChatRateLimiter
{
    private const int MaxMessages = 5;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
    private static readonly ConcurrentDictionary<(int SessionId, int UserId), ConcurrentQueue<long>> Buckets = new();

    public static bool TryAllow(int sessionId, int userId)
    {
        var key = (sessionId, userId);
        var queue = Buckets.GetOrAdd(key, _ => new ConcurrentQueue<long>());
        var now = DateTime.UtcNow.Ticks;
        var cutoff = DateTime.UtcNow.Subtract(Window).Ticks;

        while (queue.TryPeek(out var oldest) && oldest < cutoff)
            queue.TryDequeue(out _);

        if (queue.Count >= MaxMessages)
            return false;

        queue.Enqueue(now);
        return true;
    }

    /// <summary>Test helper — clear buckets between tests if needed.</summary>
    internal static void Reset() => Buckets.Clear();
}

