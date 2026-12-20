namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>Transactional, at-least-once public URL invalidation. Contains no learner data.</summary>
public sealed class IndexNowOutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PathsJson { get; set; } = "[]";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime AvailableAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? LeaseId { get; set; }
    public int Attempts { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? ErrorCode { get; set; }
}
