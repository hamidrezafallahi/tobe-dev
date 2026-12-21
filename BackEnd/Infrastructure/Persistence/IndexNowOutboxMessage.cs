namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>Transactional, at-least-once public URL invalidation. Contains no learner data.</summary>
public sealed class IndexNowOutboxMessage
{
    // Creation-only target markers resolve the database-generated ID after commit. They are
    // internal outbox values and never pass through the public URL policy as URLs.
    public const string PendingCourseCodePrefix = "@course-code:";
    public const string PendingTeacherUserPrefix = "@teacher-user:";

    public Guid Id { get; set; } = Guid.NewGuid();
    public string PathsJson { get; set; } = "[]";
    public string? SubmittedUrlsJson { get; set; }
    public int? LastHttpStatus { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime AvailableAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? LeaseId { get; set; }
    public int Attempts { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? ErrorCode { get; set; }
}
