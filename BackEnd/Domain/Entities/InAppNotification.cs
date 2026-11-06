using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN Notification — in-app delivery (P030).</summary>
public class InAppNotification : BaseEntity
{
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 500;
    public const int TemplateKeyMaxLength = 80;
    public const int RelatedEntityTypeMaxLength = 80;
    public const int PayloadMaxLength = 2000;

    public const string TemplateClassAnnouncement = "class.announcement";
    public const string TemplateSessionSoon = "session.soon";
    public const string TemplateSessionStartingSoon = "session.startingSoon";
    public const string TemplateWaitlistOffered = "waitlist.offered";
    public const string TemplateAssignmentDueSoon = "assignment.dueSoon";
    public const string TemplateInvoiceDebtReminder = "invoice.debtReminder";
    public const string EntityClassAnnouncement = "ClassAnnouncement";
    public const string EntityClassSessionOccurrence = "ClassSessionOccurrence";
    public const string EntityWaitlistEntry = "WaitlistEntry";
    public const string EntityClassAssignment = "ClassAssignment";
    public const string EntityInvoice = "Invoice";

    private InAppNotification() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public NotificationChannel Channel { get; private set; } = NotificationChannel.InApp;
    public string TemplateKey { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string? PayloadJson { get; private set; }
    public string RelatedEntityType { get; private set; } = string.Empty;
    public int RelatedEntityId { get; private set; }
    public DateTime SentAt { get; private set; }
    public DateTime? ReadAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static InAppNotification CreateInApp(
        int userId,
        string templateKey,
        string title,
        string body,
        string relatedEntityType,
        int relatedEntityId,
        string? payloadJson = null)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (string.IsNullOrWhiteSpace(templateKey))
            throw new DomainException("Template key is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Notification title is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Notification body is required.");
        if (string.IsNullOrWhiteSpace(relatedEntityType))
            throw new DomainException("Related entity type is required.");
        if (relatedEntityId <= 0)
            throw new DomainException("Related entity is required.");
        if (title.Length > TitleMaxLength)
            throw new DomainException("Notification title is too long.");
        if (body.Length > BodyMaxLength)
            throw new DomainException("Notification body is too long.");
        if (payloadJson is not null && payloadJson.Length > PayloadMaxLength)
            throw new DomainException("Notification payload is too long.");

        var notification = new InAppNotification
        {
            UserId = userId,
            Channel = NotificationChannel.InApp,
            TemplateKey = templateKey.Trim(),
            Title = title.Trim(),
            Body = body.Trim(),
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? null : payloadJson.Trim(),
            RelatedEntityType = relatedEntityType.Trim(),
            RelatedEntityId = relatedEntityId,
            SentAt = DateTime.UtcNow
        };
        notification.MarkCreated();
        return notification;
    }

    public void MarkRead(int? currentUserId = null)
    {
        if (ReadAt is not null)
            return;
        ReadAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }
}
