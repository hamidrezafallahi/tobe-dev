using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>One browser or installed app that agreed to receive native notifications for a user.</summary>
public class WebPushSubscription : BaseEntity
{
    public const int EndpointMaxLength = 1000;
    public const int KeyMaxLength = 200;

    private WebPushSubscription() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public DateTime LastSeenAt { get; private set; }

    public static WebPushSubscription Register(int userId, string endpoint, string p256dh, string auth)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new DomainException("Push endpoint is required.");

        var subscription = new WebPushSubscription { Endpoint = endpoint.Trim() };
        subscription.Refresh(userId, p256dh, auth);
        subscription.MarkCreated(userId);
        return subscription;
    }

    /// <summary>The same browser came back, possibly signed in as someone else: it now belongs to that user.</summary>
    public void Refresh(int userId, string p256dh, string auth)
    {
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth))
            throw new DomainException("Push keys are required.");

        UserId = userId;
        P256dh = p256dh.Trim();
        Auth = auth.Trim();
        LastSeenAt = DateTime.UtcNow;
        MarkUpdated(userId);
    }
}
