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

    public static LiveSessionParticipant Create(int liveSessionId, int userId, int? currentUserId = null)
    {
        if (liveSessionId <= 0)
            throw new DomainException("Live session is required.");
        if (userId <= 0)
            throw new DomainException("User is required.");

        var participant = new LiveSessionParticipant
        {
            LiveSessionId = liveSessionId,
            UserId = userId,
            HasAudio = false,
            HasVideo = false,
            JoinedAt = DateTime.UtcNow
        };
        participant.MarkCreated(currentUserId ?? userId);
        return participant;
    }

    public void Leave(int? currentUserId = null)
    {
        LeftAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }

    public void Rejoin(int? currentUserId = null)
    {
        LeftAt = null;
        JoinedAt = DateTime.UtcNow;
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
