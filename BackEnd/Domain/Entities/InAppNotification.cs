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
    public const string TemplateMidcourseSurvey = "class.midcourseSurvey";
    public const string TemplateSessionSoon = "session.soon";
    public const string TemplateSessionStartingSoon = "session.startingSoon";
    public const string TemplateWaitlistOffered = "waitlist.offered";
    public const string TemplateAssignmentDueSoon = "assignment.dueSoon";
    public const string TemplateInvoiceDebtReminder = "invoice.debtReminder";
    public const string TemplateBroadcast = "institute.broadcast";
    public const string TemplatePlacementFinished = "placement.finished";
    public const string TemplatePlacementRequested = "placement.requested";
    public const string TemplateContactRequested = "contact.requested";
    public const string TemplateReviewSubmitted = "review.submitted";
    public const string TemplateWaitlistAccepted = "waitlist.accepted";
    public const string TemplatePaymentRecorded = "payment.recorded";
    public const string TemplatePaymentReceipt = "payment.receipt";
    public const string TemplateInvoiceIssued = "invoice.issued";
    public const string TemplateInvoiceOverdue = "invoice.overdue";
    public const string TemplateEnrollmentStatus = "enrollment.status";
    public const string TemplateStudentJoined = "class.studentJoined";
    public const string TemplateStudentLeft = "class.studentLeft";
    public const string TemplateClassAssigned = "class.assigned";
    public const string TemplateSessionLive = "session.live";
    public const string TemplateSessionCancelled = "session.cancelled";
    public const string TemplateSessionMakeup = "session.makeup";
    public const string TemplateSessionNotStarted = "session.notStarted";
    public const string TemplateAttendanceAbsent = "attendance.absent";
    public const string TemplateAttendancePending = "attendance.pending";
    public const string TemplateAssignmentCreated = "assignment.created";
    public const string TemplateAssignmentGraded = "assignment.graded";
    public const string TemplateAssignmentSubmitted = "assignment.submitted";
    public const string TemplateQuizPublished = "quiz.published";
    public const string TemplateCertificateIssued = "certificate.issued";
    public const string TemplateDailyDigest = "staff.dailyDigest";
    public const string TemplateBackupFailed = "backup.failed";
    public const string TemplateFeedbackSubmitted = "feedback.submitted";
    public const string TemplateStudentRegistered = "student.registered";
    public const string EntityClassAnnouncement = "ClassAnnouncement";
    public const string EntityMidcourseSurvey = "MidcourseSurvey";
    public const string EntityNotificationBroadcast = "NotificationBroadcast";
    public const string EntityPlacementAttempt = "PlacementAttempt";
    public const string EntityPlacementRequest = "PlacementRequest";
    public const string EntityContactRequest = "ContactRequest";
    public const string EntityReview = "Review";
    public const string EntityClassEnrollment = "ClassEnrollment";
    public const string EntityPaymentRecord = "PaymentRecord";
    public const string EntityCourseClass = "CourseClass";
    public const string EntityLiveSession = "LiveSession";
    public const string EntityAttendanceRecord = "AttendanceRecord";
    public const string EntityAssignmentSubmission = "AssignmentSubmission";
    public const string EntityClassQuiz = "ClassQuiz";
    public const string EntityCertificate = "Certificate";
    /// <summary>Id is yyyymmdd: for what goes out at most once a day.</summary>
    public const string EntityDay = "Day";
    public const string EntityClassSessionOccurrence = "ClassSessionOccurrence";
    public const string EntityWaitlistEntry = "WaitlistEntry";
    public const string EntityClassAssignment = "ClassAssignment";
    public const string EntityInvoice = "Invoice";
    public const string EntityUser = "User";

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

    /// <summary>The same event has news again (a changed grade, a new enrollment status): new text, unread again.</summary>
    public void Resend(string title, string body, string? payloadJson, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Notification title is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Notification body is required.");
        if (title.Length > TitleMaxLength)
            throw new DomainException("Notification title is too long.");
        if (body.Length > BodyMaxLength)
            throw new DomainException("Notification body is too long.");

        Title = title.Trim();
        Body = body.Trim();
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? null : payloadJson.Trim();
        SentAt = DateTime.UtcNow;
        ReadAt = null;
        MarkUpdated(currentUserId);
    }

    public void MarkRead(int? currentUserId = null)
    {
        if (ReadAt is not null)
            return;
        ReadAt = DateTime.UtcNow;
        MarkUpdated(currentUserId);
    }
}
