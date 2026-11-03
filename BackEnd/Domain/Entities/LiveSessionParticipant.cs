using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class LiveSessionParticipant : BaseEntity
{
    private LiveSessionParticipant() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public bool HasAudio { get; private set; }
    public bool HasVideo { get; private set; }
    public DateTime JoinedAt { get; private set; }
    public DateTime? LeftAt { get; private set; }
    /// <summary>P072 — kicked users cannot rejoin until UnlockJoin.</summary>
    public bool IsKicked { get; private set; }
    /// <summary>P073 — student raised hand; cleared on leave/ack.</summary>
    public bool IsHandRaised { get; private set; }
    /// <summary>P074 — false while in waiting room; true after teacher admit (or when waiting room off).</summary>
    public bool IsAdmitted { get; private set; }
    /// <summary>Entered through the session's public link rather than as a class member.</summary>
    public bool ViaPublicLink { get; private set; }
    /// <summary>Seconds this participant spoke (self-measured from the local mic level and reported by the client).</summary>
    public int TalkSeconds { get; private set; }

    public const int MaxTalkReportSeconds = 30;

    /// <summary>Adds a client talk-time report. Each report is capped so one bad client cannot inflate the total.</summary>
    public void AddTalkSeconds(int seconds)
    {
        if (seconds <= 0 || !IsPresent || !IsAdmitted)
            return;
        TalkSeconds += Math.Min(seconds, MaxTalkReportSeconds);
    }

    public static LiveSessionParticipant Create(
        int liveSessionId,
        int userId,
        bool admitted = true,
        int? currentUserId = null)
    {
        if (liveSessionId <= 0)
            throw new DomainException("Live session is required.");
        if (userId <= 0)
            throw new DomainException("User is required.");

        // Mic and camera are allowed from the start; the student has to ask only after the teacher turns them off.
        var participant = new LiveSessionParticipant
        {
            LiveSessionId = liveSessionId,
            UserId = userId,
            HasAudio = true,
            HasVideo = true,
            IsKicked = false,
            IsHandRaised = false,
            IsAdmitted = admitted,
            JoinedAt = DateTime.UtcNow
        };
        participant.MarkCreated(currentUserId ?? userId);
        return participant;
    }

    /// <summary>
    /// Pass for someone who opened the public link: not in the room yet (LeftAt set), so the
    /// normal join then takes the rejoin path and applies lock / waiting-room / capacity rules.
    /// </summary>
    public static LiveSessionParticipant CreateLinkPass(int liveSessionId, int userId)
    {
        var participant = Create(liveSessionId, userId, admitted: false, currentUserId: userId);
        participant.ViaPublicLink = true;
        participant.LeftAt = participant.JoinedAt;
        return participant;
    }

    public void Leave(int? currentUserId = null)
    {
        LeftAt = DateTime.UtcNow;
        IsHandRaised = false;
        IsAdmitted = false;
        MarkUpdated(currentUserId);
    }

    public void MarkKicked(int? currentUserId = null)
    {
        IsKicked = true;
        IsHandRaised = false;
        IsAdmitted = false;
        MarkUpdated(currentUserId);
    }

    public void ClearKick(int? currentUserId = null)
    {
        IsKicked = false;
        MarkUpdated(currentUserId);
    }

    public void Rejoin(bool admitted = true, int? currentUserId = null)
    {
        if (IsKicked)
            throw new DomainException("You were removed from this session. Wait until the teacher unlocks join.");
        LeftAt = null;
        JoinedAt = DateTime.UtcNow;
        IsHandRaised = false;
        IsAdmitted = admitted;
        MarkUpdated(currentUserId);
    }

    public void Admit(int? currentUserId = null)
    {
        if (!IsPresent)
            throw new DomainException("Not present in session.");
        IsAdmitted = true;
        MarkUpdated(currentUserId);
    }

    public void RaiseHand(int? currentUserId = null)
    {
        if (!IsPresent)
            throw new DomainException("Not present in session.");
        if (!IsAdmitted)
            throw new DomainException("Waiting for teacher admission.");
        IsHandRaised = true;
        MarkUpdated(currentUserId);
    }

    public void LowerHand(int? currentUserId = null)
    {
        IsHandRaised = false;
        MarkUpdated(currentUserId);
    }

    public void SetMediaPermission(bool hasAudio, bool hasVideo, int? currentUserId = null)
    {
        HasAudio = hasAudio;
        HasVideo = hasVideo;
        MarkUpdated(currentUserId);
    }

    public bool IsPresent => LeftAt is null;
}
