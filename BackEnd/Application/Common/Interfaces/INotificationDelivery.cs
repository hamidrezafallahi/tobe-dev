namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>A notification already saved in the bell, on its way to the users' open pages and devices.</summary>
public sealed record UserNotificationMessage(
    IReadOnlyList<int> UserIds,
    string Title,
    string Body,
    string Url,
    string Tag,
    bool Urgent = false,
    string? ActionLabel = null,
    string? RelatedEntityType = null,
    int? RelatedEntityId = null,
    /// <summary>Of <see cref="UserIds"/>, those who chose no device notification for this; their open pages still update.</summary>
    IReadOnlyCollection<int>? PushMutedUserIds = null);

/// <summary>Hands a saved notification to the background sender, so a slow push service never delays a request.</summary>
public interface INotificationQueue
{
    void Enqueue(UserNotificationMessage message);
}

public sealed record PushTarget(string Endpoint, string P256dh, string Auth);

public enum PushSendResult
{
    Delivered,
    /// <summary>The push service says this subscription no longer exists.</summary>
    Gone,
    Failed
}

public interface IPushSender
{
    bool Enabled { get; }
    string? PublicKey { get; }
    Task<PushSendResult> SendAsync(PushTarget target, string payloadJson, CancellationToken cancellationToken);
}
