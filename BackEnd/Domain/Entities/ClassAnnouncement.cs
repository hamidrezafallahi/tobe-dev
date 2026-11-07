using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN Announcement — class-scoped only (P029). No institute-wide.</summary>
public class ClassAnnouncement : BaseEntity
{
    public const int BodyMaxLength = 2000;
    public const int TitleMaxLength = 120;
    public const string DefaultTitle = "اعلان کلاس";

    private ClassAnnouncement() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int AuthorUserId { get; private set; }
    public User Author { get; private set; } = null!;
    public string Title { get; private set; } = DefaultTitle;
    public string Body { get; private set; } = string.Empty;
    public DateTime PublishedAt { get; private set; }

    public static ClassAnnouncement Publish(int classId, int authorUserId, string body, string? title = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (authorUserId <= 0)
            throw new DomainException("Author is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Announcement body is required.");
        if (body.Trim().Length > BodyMaxLength)
            throw new DomainException("Announcement body is too long.");
        if (title?.Trim().Length > TitleMaxLength)
            throw new DomainException("Notification title is too long.");

        var announcement = new ClassAnnouncement
        {
            ClassId = classId,
            AuthorUserId = authorUserId,
            Title = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim(),
            Body = body.Trim(),
            PublishedAt = DateTime.UtcNow
        };
        announcement.MarkCreated(authorUserId);
        return announcement;
    }
}
