namespace LanguageInstitute.Domain.Enums;

public enum LiveSessionStatus
{
    Open = 0,
    Closed = 1
}

/// <summary>P081 / DOMAIN §4.4 — recording metadata only (not a full media pipeline).</summary>
public enum RecordingStatus
{
    None = 0,
    Pending = 1,
    Available = 2,
    Failed = 3
}

public enum MediaType
{
    Pdf = 0,
    Audio = 1,
    Video = 2,
    Document = 3,
    Worksheet = 4
}

/// <summary>Audio/video library files: whether a copy every browser can play has been made.</summary>
public enum PlaybackStatus
{
    /// <summary>Not looked at yet (new upload, or uploaded before conversion existed).</summary>
    Unchecked = 0,
    Converting = 1,
    /// <summary>Plays everywhere: the original as it is, or the converted copy.</summary>
    Ready = 2,
    /// <summary>Conversion failed; the original is served.</summary>
    Failed = 3
}

public enum AcademicTermStatus
{
    Open = 0,
    Closed = 1
}

/// <summary>DOMAIN §7.1 EnrollmentStatus</summary>
public enum EnrollmentStatus
{
    PendingPayment = 0,
    Active = 1,
    Suspended = 2,
    Dropped = 3,
    Completed = 4,
    TransferredOut = 5
}

/// <summary>DOMAIN §7.4 OccurrenceStatus</summary>
public enum OccurrenceStatus
{
    Scheduled = 0,
    Live = 1,
    Completed = 2,
    Cancelled = 3
}

/// <summary>DOMAIN §4.7 AttendanceStatus · INV-51</summary>
public enum AttendanceStatus
{
    Present = 0,
    Late = 1,
    Absent = 2,
    Excused = 3
}

/// <summary>DOMAIN §4.7 AttendanceSource</summary>
public enum AttendanceSource
{
    Manual = 0,
    LiveSessionAuto = 1
}

/// <summary>Who a staff notification goes to. Class, Course and Program reach the students enrolled there.</summary>
public enum BroadcastAudience
{
    AllUsers = 0,
    AllStudents = 1,
    Class = 2,
    Course = 3,
    Program = 4,
    AllStaff = 5,
    AllTeachers = 6
}

/// <summary>What a user can silence on their devices, one switch per category.</summary>
public enum NotificationCategory
{
    Classes = 0,
    Homework = 1,
    Billing = 2,
    Enrollment = 3,
    Admin = 4
}

/// <summary>DOMAIN §4.9 Notification channel (P030 in-app only).</summary>
public enum NotificationChannel
{
    InApp = 0,
    Email = 1,
    Sms = 2
}

/// <summary>DOMAIN §4.3 WaitlistEntry status (P019).</summary>
public enum WaitlistStatus
{
    Waiting = 0,
    Offered = 1,
    Accepted = 2,
    Expired = 3,
    Cancelled = 4
}

/// <summary>DOMAIN §4.5 module content link (P034/P049).</summary>
public enum ModuleContentType
{
    Library = 0,
    Grammar = 1,
    ExternalLink = 2
}

/// <summary>DOMAIN §4.6 Assignment submission type (P035).</summary>
public enum SubmissionType
{
    File = 0,
    Text = 1,
    Link = 2,
    Mixed = 3
}

/// <summary>DOMAIN §7.5 SubmissionStatus (P037 grades Submitted → Returned).</summary>
public enum SubmissionStatus
{
    Draft = 0,
    Submitted = 1,
    Returned = 2,
    Resubmitted = 3
}

/// <summary>DOMAIN §4.6 Quiz question kinds (P040). FillBlank is later.</summary>
public enum QuizQuestionType
{
    MultipleChoice = 0,
    TrueFalse = 1
}

/// <summary>DOMAIN §7.3 InvoiceStatus (P054 Issued; P055 Paid; P056 Overdue job).</summary>
public enum InvoiceStatus
{
    Draft = 0,
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Void = 4,
    Overdue = 5
}

/// <summary>DOMAIN §4.8 PaymentRecord.Method (P055 manual Cash/Card/Transfer; P064 OnlineGateway sandbox).</summary>
public enum PaymentMethod
{
    Cash = 0,
    Card = 1,
    Transfer = 2,
    OnlineGateway = 3
}

/// <summary>P064 — sandbox online payment intent lifecycle.</summary>
public enum OnlinePaymentIntentStatus
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    Expired = 3
}

/// <summary>DOMAIN §4.7 Certificate.Type (P086 Attendance; Completion/Achievement later).</summary>
public enum CertificateType
{
    Attendance = 0,
    Completion = 1,
    Achievement = 2
}

/// <summary>Public site — how a teacher teaches / how a course is offered. Flags so a teacher can offer several.</summary>
[Flags]
public enum TeachingModes
{
    None = 0,
    Online = 1,
    Private = 2,
    SemiPrivate = 4,
    Group = 8,
    InPerson = 16
}

/// <summary>Where a class meets: the live online room (the default) or at the institute.</summary>
public enum ClassDeliveryMode
{
    Online = 0,
    InPerson = 1
}

/// <summary>Who a class is for; <see cref="Entities.CourseClass.CapacityRange"/> gives the seats of each format.</summary>
public enum ClassFormat
{
    Group = 0,
    SemiPrivate = 1,
    Private = 2
}

/// <summary>Public site — what a learner review is about.</summary>
public enum ReviewTargetType
{
    Institute = 0,
    Teacher = 1
}

/// <summary>Public site — reviews are shown only after Staff approval.</summary>
public enum ReviewStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

/// <summary>Public placement (level assessment) request follow-up by Staff.</summary>
public enum PlacementRequestStatus
{
    New = 0,
    Contacted = 1,
    Scheduled = 2,
    Done = 3,
    Cancelled = 4
}

/// <summary>Outcome of the staff SMS notification for a public request.</summary>
public enum SmsNotifyStatus
{
    NotSent = 0,
    Sent = 1,
    Failed = 2,
    Disabled = 3
}
