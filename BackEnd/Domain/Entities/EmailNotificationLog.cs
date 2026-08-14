using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>Outbound email delivery log for deduplication (P031).</summary>
public class EmailNotificationLog : BaseEntity
{
    public const int TemplateKeyMaxLength = 80;
    public const int RelatedEntityTypeMaxLength = 80;
    public const int ToEmailMaxLength = 256;
    public const int SubjectMaxLength = 200;

    private EmailNotificationLog() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public NotificationChannel Channel { get; private set; } = NotificationChannel.Email;
    public string TemplateKey { get; private set; } = string.Empty;
    public string RelatedEntityType { get; private set; } = string.Empty;
    public int RelatedEntityId { get; private set; }
    public string ToEmail { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public DateTime SentAt { get; private set; }

    public static EmailNotificationLog Create(
        int userId,
        string templateKey,
        string relatedEntityType,
        int relatedEntityId,
        string toEmail,
        string subject)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");
        if (string.IsNullOrWhiteSpace(templateKey))
            throw new DomainException("Template key is required.");
        if (string.IsNullOrWhiteSpace(relatedEntityType))
            throw new DomainException("Related entity type is required.");
        if (relatedEntityId <= 0)
            throw new DomainException("Related entity is required.");
        if (string.IsNullOrWhiteSpace(toEmail))
            throw new DomainException("Recipient email is required.");
        if (string.IsNullOrWhiteSpace(subject))
            throw new DomainException("Email subject is required.");
        if (toEmail.Length > ToEmailMaxLength)
            throw new DomainException("Recipient email is too long.");
        if (subject.Length > SubjectMaxLength)
            throw new DomainException("Email subject is too long.");

        var log = new EmailNotificationLog
        {
            UserId = userId,
            Channel = NotificationChannel.Email,
            TemplateKey = templateKey.Trim(),
            RelatedEntityType = relatedEntityType.Trim(),
            RelatedEntityId = relatedEntityId,
            ToEmail = toEmail.Trim().ToLowerInvariant(),
            Subject = subject.Trim(),
            SentAt = DateTime.UtcNow
        };
        log.MarkCreated();
        return log;
    }
}
