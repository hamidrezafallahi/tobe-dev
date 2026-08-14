using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN Announcement — class-scoped only (P029). No institute-wide, no push.</summary>
public class ClassAnnouncement : BaseEntity
{
    public const int BodyMaxLength = 2000;

    private ClassAnnouncement() { }

    public int ClassId { get; private set; }
    public CourseClass Class { get; private set; } = null!;
    public int AuthorUserId { get; private set; }
    public User Author { get; private set; } = null!;
    public string Body { get; private set; } = string.Empty;
    public DateTime PublishedAt { get; private set; }

    public static ClassAnnouncement Publish(int classId, int authorUserId, string body)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (authorUserId <= 0)
            throw new DomainException("Author is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Announcement body is required.");
        if (body.Trim().Length > BodyMaxLength)
            throw new DomainException("Announcement body is too long.");

        var announcement = new ClassAnnouncement
        {
            ClassId = classId,
            AuthorUserId = authorUserId,
            Body = body.Trim(),
            PublishedAt = DateTime.UtcNow
        };
        announcement.MarkCreated(authorUserId);
        return announcement;
    }
}
