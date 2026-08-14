using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// P024 — suggest Present/Late/Absent from live presence (teacher must confirm).
/// PresentSeconds ≥ max(5min, 25% session) ⇒ Present; joined but below ⇒ Late; never joined ⇒ Absent.
/// </summary>
public static class LiveAttendancePolicy
{
    public const int MinPresentThresholdSeconds = 5 * 60;

    public static int PresentThresholdSeconds(int sessionDurationSeconds)
    {
        var duration = Math.Max(1, sessionDurationSeconds);
        // Short live rooms (common in tests / makeup): 25% with 30s floor.
        if (duration < 20 * 60)
            return Math.Max(30, duration / 4);
        return Math.Max(MinPresentThresholdSeconds, duration / 4);
    }

    public static int PresentSeconds(DateTime joinedAt, DateTime? leftAt, DateTime sessionEndOrNow)
    {
        var end = leftAt ?? sessionEndOrNow;
        if (end < joinedAt)
            return 0;
        return (int)Math.Floor((end - joinedAt).TotalSeconds);
    }

    public static AttendanceStatus Suggest(int presentSeconds, int sessionDurationSeconds, bool everJoined)
    {
        if (!everJoined)
            return AttendanceStatus.Absent;

        var threshold = PresentThresholdSeconds(sessionDurationSeconds);
        return presentSeconds >= threshold
            ? AttendanceStatus.Present
            : AttendanceStatus.Late;
    }
}
