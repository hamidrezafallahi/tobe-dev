using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Public site — a learner's rating (1..5) and comment about the institute or a teacher.
/// Visible publicly only after Staff approval. One review per author per target; resubmitting edits it.
/// </summary>
public class Review : BaseEntity
{
    public const int CommentMaxLength = 2000;
    public const int AuthorNameMaxLength = 120;
    public const int ModerationNoteMaxLength = 500;

    private Review() { }

    public ReviewTargetType TargetType { get; private set; }
    /// <summary>Teacher user id when <see cref="TargetType"/> is Teacher; null for Institute.</summary>
    public int? TeacherUserId { get; private set; }
    public User? Teacher { get; private set; }
    public int AuthorUserId { get; private set; }
    public User Author { get; private set; } = null!;
    /// <summary>Snapshot of the name shown publicly (first name + last initial).</summary>
    public string AuthorDisplayName { get; private set; } = string.Empty;
    public int Rating { get; private set; }
    public string Comment { get; private set; } = string.Empty;
    public ReviewStatus Status { get; private set; } = ReviewStatus.Pending;
    public DateTime? ModeratedAt { get; private set; }
    public int? ModeratedByUserId { get; private set; }
    public string? ModerationNote { get; private set; }

    public static Review Create(
        ReviewTargetType targetType,
        int? teacherUserId,
        int authorUserId,
        string authorFullName,
        int rating,
        string comment)
    {
        if (authorUserId <= 0)
            throw new DomainException("Author is required.");
        if (targetType == ReviewTargetType.Teacher && teacherUserId is null or <= 0)
            throw new DomainException("Teacher is required for a teacher review.");
        if (targetType == ReviewTargetType.Institute && teacherUserId is not null)
            throw new DomainException("Institute review cannot reference a teacher.");
        if (!Enum.IsDefined(targetType))
            throw new DomainException("Review target is invalid.");

        var review = new Review
        {
            TargetType = targetType,
            TeacherUserId = teacherUserId,
            AuthorUserId = authorUserId,
            AuthorDisplayName = ToDisplayName(authorFullName)
        };
        review.ApplyContent(rating, comment);
        review.MarkCreated(authorUserId);
        return review;
    }

    /// <summary>Author edits the review; it goes back to moderation.</summary>
    public void Edit(int rating, string comment, string authorFullName)
    {
        ApplyContent(rating, comment);
        AuthorDisplayName = ToDisplayName(authorFullName);
        Status = ReviewStatus.Pending;
        ModeratedAt = null;
        ModeratedByUserId = null;
        ModerationNote = null;
        MarkUpdated(AuthorUserId);
    }

    public void Approve(int moderatorUserId, string? note = null) =>
        Moderate(ReviewStatus.Approved, moderatorUserId, note);

    public void Reject(int moderatorUserId, string? note = null) =>
        Moderate(ReviewStatus.Rejected, moderatorUserId, note);

    private void Moderate(ReviewStatus status, int moderatorUserId, string? note)
    {
        if (moderatorUserId <= 0)
            throw new DomainException("Moderator is required.");
        Status = status;
        ModeratedAt = DateTime.UtcNow;
        ModeratedByUserId = moderatorUserId;
        ModerationNote = TeacherProfile.Limit(note, ModerationNoteMaxLength, "Moderation note");
        MarkUpdated(moderatorUserId);
    }

    private void ApplyContent(int rating, string comment)
    {
        if (rating is < 1 or > 5)
            throw new DomainException("Rating must be between 1 and 5.");
        if (string.IsNullOrWhiteSpace(comment))
            throw new DomainException("Comment is required.");
        var trimmed = comment.Trim();
        if (trimmed.Length < 5)
            throw new DomainException("Comment must be at least 5 characters.");
        if (trimmed.Length > CommentMaxLength)
            throw new DomainException($"Comment must be at most {CommentMaxLength} characters.");
        Rating = rating;
        Comment = trimmed;
    }

    /// <summary>"Sara Ahmadi" → "Sara A." — avoids publishing a learner's full name.</summary>
    public static string ToDisplayName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "زبان‌آموز";
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var display = parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
        return display.Length > AuthorNameMaxLength ? display[..AuthorNameMaxLength] : display;
    }
}
