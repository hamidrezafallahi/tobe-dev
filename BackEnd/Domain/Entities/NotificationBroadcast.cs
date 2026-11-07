using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>A notification staff sent to a chosen audience; each recipient gets one <see cref="InAppNotification"/>.</summary>
public class NotificationBroadcast : BaseEntity
{
    public const int TitleMaxLength = 120;
    /// <summary>Equal to the notification body limit, so the whole text reaches the bell and the device.</summary>
    public const int BodyMaxLength = InAppNotification.BodyMaxLength;
    public const int TargetNameMaxLength = 200;
    public const string DefaultTitle = "اعلان";

    private NotificationBroadcast() { }

    public BroadcastAudience Audience { get; private set; }
    public int? TargetId { get; private set; }
    /// <summary>Name of the class, course or program when it was sent; history stays readable after a rename.</summary>
    public string? TargetName { get; private set; }
    public int AuthorUserId { get; private set; }
    public User Author { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public int RecipientCount { get; private set; }
    public DateTime PublishedAt { get; private set; }

    public static NotificationBroadcast Publish(
        BroadcastAudience audience,
        int? targetId,
        string? targetName,
        int authorUserId,
        string? title,
        string body,
        int recipientCount)
    {
        if (authorUserId <= 0)
            throw new DomainException("Author is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Notification body is required.");
        if (body.Trim().Length > BodyMaxLength)
            throw new DomainException("Notification body is too long.");
        if (title?.Trim().Length > TitleMaxLength)
            throw new DomainException("Notification title is too long.");

        var name = targetName?.Trim();
        var broadcast = new NotificationBroadcast
        {
            Audience = audience,
            TargetId = targetId,
            TargetName = name?.Length > TargetNameMaxLength ? name[..TargetNameMaxLength] : name,
            AuthorUserId = authorUserId,
            Title = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim(),
            Body = body.Trim(),
            RecipientCount = recipientCount,
            PublishedAt = DateTime.UtcNow
        };
        broadcast.MarkCreated(authorUserId);
        return broadcast;
    }
}
