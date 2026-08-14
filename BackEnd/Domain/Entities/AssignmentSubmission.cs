using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.6 Submission — one row per (Assignment, Student) (P036).</summary>
public class AssignmentSubmission : BaseEntity
{
    public const int BodyTextMaxLength = 8000;
    public const int FilePathMaxLength = 500;
    public const int OriginalFileNameMaxLength = 200;
    public const int LinkUrlMaxLength = 500;
    public const int FeedbackMaxLength = 4000;

    private AssignmentSubmission() { }

    public int AssignmentId { get; private set; }
    public ClassAssignment Assignment { get; private set; } = null!;
    public int StudentUserId { get; private set; }
    public User Student { get; private set; } = null!;
    public DateTime? SubmittedAt { get; private set; }
    public string? BodyText { get; private set; }
    public string? FilePath { get; private set; }
    public string? OriginalFileName { get; private set; }
    public string? LinkUrl { get; private set; }
    public SubmissionStatus Status { get; private set; } = SubmissionStatus.Draft;
    public bool IsLate { get; private set; }
    public int? Score { get; private set; }
    public string? Feedback { get; private set; }
    public int? GradedByUserId { get; private set; }
    public User? GradedBy { get; private set; }
    public DateTime? GradedAt { get; private set; }
    public int? RubricContent { get; private set; }
    public int? RubricOrganization { get; private set; }
    public int? RubricLanguage { get; private set; }

    public static AssignmentSubmission CreateDraft(
        int assignmentId,
        int studentUserId,
        string? bodyText = null,
        string? filePath = null,
        string? originalFileName = null,
        string? linkUrl = null,
        int? currentUserId = null)
    {
        if (assignmentId <= 0)
            throw new DomainException("Assignment is required.");
        if (studentUserId <= 0)
            throw new DomainException("Student is required.");

        var submission = new AssignmentSubmission
        {
            AssignmentId = assignmentId,
            StudentUserId = studentUserId,
            Status = SubmissionStatus.Draft
        };
        submission.ApplyContent(bodyText, filePath, originalFileName, linkUrl);
        submission.MarkCreated(currentUserId ?? studentUserId);
        return submission;
    }

    public void UpdateDraft(
        string? bodyText,
        string? filePath,
        string? originalFileName,
        string? linkUrl,
        int? currentUserId = null)
    {
        EnsureDraft();
        ApplyContent(bodyText, filePath, originalFileName, linkUrl);
        MarkUpdated(currentUserId);
    }

    public void Submit(
        SubmissionType submissionType,
        DateTime dueAtUtc,
        bool allowLate,
        int? currentUserId = null)
    {
        EnsureDraft();
        EnsureRequiredContent(submissionType);

        var now = DateTime.UtcNow;
        var due = DateTime.SpecifyKind(dueAtUtc, DateTimeKind.Utc);
        var isLate = now > due;
        if (isLate && !allowLate)
            throw new DomainException("Late submissions are not allowed for this assignment.");

        Status = SubmissionStatus.Submitted;
        SubmittedAt = now;
        IsLate = isLate;
        MarkUpdated(currentUserId);
    }

    public void Grade(
        int score,
        int maxScore,
        string? feedback,
        int gradedByUserId,
        int? rubricContent = null,
        int? rubricOrganization = null,
        int? rubricLanguage = null,
        int? currentUserId = null)
    {
        if (Status is not (SubmissionStatus.Submitted or SubmissionStatus.Returned or SubmissionStatus.Resubmitted))
            throw new DomainException("Only a submitted assignment can be graded.");
        if (maxScore <= 0)
            throw new DomainException("Max score must be positive.");
        if (gradedByUserId <= 0)
            throw new DomainException("Grader is required.");

        var hasRubric = rubricContent is not null
            || rubricOrganization is not null
            || rubricLanguage is not null;
        if (hasRubric)
        {
            if (rubricContent is null || rubricOrganization is null || rubricLanguage is null)
                throw new DomainException("All three writing rubric scores are required.");
            WritingRubric.EnsureValid(
                rubricContent.Value, rubricOrganization.Value, rubricLanguage.Value, maxScore);
            score = WritingRubric.Combine(
                rubricContent.Value, rubricOrganization.Value, rubricLanguage.Value);
            RubricContent = rubricContent;
            RubricOrganization = rubricOrganization;
            RubricLanguage = rubricLanguage;
        }
        else
        {
            if (score < 0 || score > maxScore)
                throw new DomainException("Score must be between 0 and max score.");
            RubricContent = null;
            RubricOrganization = null;
            RubricLanguage = null;
        }

        Score = score;
        Feedback = NormalizeOptional(feedback, FeedbackMaxLength, "Feedback is too long.");
        GradedByUserId = gradedByUserId;
        GradedAt = DateTime.UtcNow;
        Status = SubmissionStatus.Returned;
        MarkUpdated(currentUserId ?? gradedByUserId);
    }

    private void EnsureDraft()
    {
        if (Status != SubmissionStatus.Draft)
            throw new DomainException("Only a draft submission can be changed.");
    }

    private void ApplyContent(
        string? bodyText,
        string? filePath,
        string? originalFileName,
        string? linkUrl)
    {
        if (bodyText is not null)
            BodyText = NormalizeOptional(bodyText, BodyTextMaxLength, "Body text is too long.");
        if (filePath is not null)
        {
            FilePath = NormalizeOptional(filePath, FilePathMaxLength, "File path is too long.");
            OriginalFileName = NormalizeOptional(
                originalFileName, OriginalFileNameMaxLength, "File name is too long.");
        }
        if (linkUrl is not null)
            LinkUrl = NormalizeOptional(linkUrl, LinkUrlMaxLength, "Link is too long.");
    }

    private void EnsureRequiredContent(SubmissionType submissionType)
    {
        var hasText = !string.IsNullOrWhiteSpace(BodyText);
        var hasFile = !string.IsNullOrWhiteSpace(FilePath);
        var hasLink = !string.IsNullOrWhiteSpace(LinkUrl);

        switch (submissionType)
        {
            case SubmissionType.Text:
                if (!hasText)
                    throw new DomainException("Text is required for this assignment.");
                break;
            case SubmissionType.File:
                if (!hasFile)
                    throw new DomainException("A file is required for this assignment.");
                break;
            case SubmissionType.Link:
                if (!hasLink)
                    throw new DomainException("A link is required for this assignment.");
                break;
            default:
                if (!hasText && !hasFile && !hasLink)
                    throw new DomainException("Add text, a file, or a link before submitting.");
                break;
        }
    }

    private static string? NormalizeOptional(string? value, int maxLength, string tooLongMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException(tooLongMessage);
        return trimmed;
    }
}
