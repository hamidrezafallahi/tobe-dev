using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

public class ChatMessage : BaseEntity
{
    private ChatMessage() { }

    public int LiveSessionId { get; private set; }
    public LiveSession LiveSession { get; private set; } = null!;
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string Body { get; private set; } = string.Empty;
    public DateTime SentAt { get; private set; }
    /// <summary>P077 — teacher moderation hide (message remains but body is suppressed in UI).</summary>
    public bool IsHidden { get; private set; }

    public static ChatMessage Create(int liveSessionId, int userId, string body, int? currentUserId = null)
    {
        if (liveSessionId <= 0)
            throw new DomainException("Live session is required.");
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Message body is required.");
        if (body.Length > 2000)
            throw new DomainException("Message body is too long.");

        var message = new ChatMessage
        {
            LiveSessionId = liveSessionId,
            UserId = userId,
            Body = body.Trim(),
            SentAt = DateTime.UtcNow,
            IsHidden = false
        };
        message.MarkCreated(currentUserId ?? userId);
        return message;
    }

    public void Hide(int? moderatorUserId = null)
    {
        if (IsHidden)
            return;
        IsHidden = true;
        MarkUpdated(moderatorUserId);
    }
}