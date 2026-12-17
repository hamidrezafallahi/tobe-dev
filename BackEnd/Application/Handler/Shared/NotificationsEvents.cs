using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Classes;
using Microsoft.EntityFrameworkCore;
using T = LanguageInstitute.Domain.Entities.InAppNotification;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>Who hears about each business event, and in what words. Sweeps (reminders) are in NotificationsSweeps.cs.</summary>
public sealed partial class UserNotifier
{
    public Task MidcourseSurveyAsync(int classId, DateTime now) => Guard(() =>
        LanguageInstitute.Application.Features.Surveys.MidcourseSurveyRelease.TryNotifyAsync(
            db, this, classId, now, CancellationToken.None));

    // ─── Reception: someone needs an answer or a class ──────────────────────

    /// <summary>A student finished the placement test and has no class yet, so reception should enroll them.</summary>
    public Task PlacementTestFinishedAsync(int attemptId, int userId, string? recommendedLevel) => Guard(async () =>
    {
        var user = await db.Users.Where(u => u.Id == userId)
            .Select(u => new { FullName = (u.FirstName + " " + u.LastName), u.Phone, u.Email, Role = u.Role.Name })
            .FirstOrDefaultAsync(CancellationToken.None);
        if (user is null || user.Role != RoleNames.Student)
            return;
        if (await NotificationFanOut.ReachableEnrollments(db).AnyAsync(e => e.StudentUserId == userId, CancellationToken.None))
            return;

        await SendCoreAsync(await ReceptionAsync(), new NotificationDraft(
            T.TemplatePlacementFinished,
            "تعیین سطح انجام شد؛ نیاز به ثبت‌نام",
            NotificationText.Join(
                user.FullName,
                string.IsNullOrWhiteSpace(recommendedLevel) ? null : $"سطح پیشنهادی: {recommendedLevel}",
                user.Phone ?? user.Email),
            T.EntityPlacementAttempt,
            attemptId,
            "/dashboard/placement/admit"));
    });

    public Task PlacementRequestedAsync(PlacementRequest request) => Guard(async () =>
        await SendCoreAsync(await ReceptionAsync(), new NotificationDraft(
            T.TemplatePlacementRequested,
            "درخواست تعیین سطح جدید",
            NotificationText.Join($"{request.FirstName} {request.LastName}", request.Phone, request.Language, request.CurrentLevel),
            T.EntityPlacementRequest,
            request.Id,
            "/dashboard/placement-requests")));

    public Task ContactRequestedAsync(ContactRequest request) => Guard(async () =>
        await SendCoreAsync(await ReceptionAsync(), new NotificationDraft(
            T.TemplateContactRequested,
            "درخواست تماس جدید",
            NotificationText.Join(
                $"{request.FirstName} {request.LastName}",
                request.PhoneNumber,
                string.IsNullOrWhiteSpace(request.Message) ? null : NotificationText.Fit(request.Message, 100)),
            T.EntityContactRequest,
            request.Id,
            "/dashboard/contact-requests")));

    public Task ReviewSubmittedAsync(int reviewId, string authorName, int rating) => Guard(async () =>
        await SendCoreAsync(await ReceptionAsync(), new NotificationDraft(
            T.TemplateReviewSubmitted,
            "نظر تازه در انتظار تأیید",
            NotificationText.Join(authorName, $"امتیاز {NotificationText.Number(rating)} از ۵"),
            T.EntityReview,
            reviewId,
            "/dashboard/reviews")));

    /// <summary>Someone made their own account on the site; an account staff created needs no news.</summary>
    public Task StudentRegisteredAsync(User student) => Guard(async () =>
        await SendCoreAsync(await ReceptionAsync(), new NotificationDraft(
            T.TemplateStudentRegistered,
            "زبان‌آموز تازه ثبت‌نام کرد",
            NotificationText.Join(student.FullName, student.Phone ?? student.Email),
            T.EntityUser,
            student.Id,
            "/dashboard/users")));

    /// <summary>
    /// Tells the director the box has news, without the text or the row: the box keeps only the day of each message,
    /// and a saved notification must not tie one to the minute it was sent. So there is one row a day, and later
    /// messages only bring it back as unread.
    /// </summary>
    public Task FeedbackSubmittedAsync() => Guard(async () =>
    {
        var day = DayKey(DateTime.UtcNow);
        await SendCoreAsync(await UsersInRoleAsync(RoleNames.Director), new NotificationDraft(
            T.TemplateFeedbackSubmitted,
            "پیشنهاد یا انتقاد تازه",
            "پیام تازه‌ای در صندوق پیشنهادها و انتقادها ثبت شد.",
            T.EntityDay,
            day,
            "/dashboard/feedback",
            Repeat: true));
    });

    public Task WaitlistAcceptedAsync(ClassEnrollment enrollment, CourseClass courseClass, string studentName) => Guard(async () =>
    {
        var recipients = await ReceptionAsync();
        await SendCoreAsync(recipients, new NotificationDraft(
            T.TemplateWaitlistAccepted,
            "پیشنهاد لیست انتظار پذیرفته شد",
            NotificationText.Join(studentName, courseClass.Title),
            T.EntityClassEnrollment,
            enrollment.Id,
            $"/dashboard/classes/{courseClass.Id}/enrollments"));
        await TeacherStudentJoinedAsync(enrollment.Id, courseClass, studentName);
    });

    // ─── Money ──────────────────────────────────────────────────────────────

    /// <summary>Tells the director who paid what for which class and course, and gives the student a receipt.</summary>
    public Task PaymentRecordedAsync(Invoice invoice, PaymentRecord payment, int actorUserId) => Guard(async () =>
    {
        var payer = await db.Users.Where(u => u.Id == invoice.StudentUserId)
            .Select(u => new { FullName = (u.FirstName + " " + u.LastName), u.Phone, u.Email })
            .FirstOrDefaultAsync(CancellationToken.None);
        var placement = invoice.EnrollmentId is int enrollmentId
            ? await db.ClassEnrollments.Where(e => e.Id == enrollmentId)
                .Select(e => new { Class = e.Class.Title, Course = e.Class.Course != null ? e.Class.Course.Name : null })
                .FirstOrDefaultAsync(CancellationToken.None)
            : null;

        var amount = NotificationText.Money(payment.Amount, invoice.Currency);
        var directors = (await UsersInRoleAsync(RoleNames.Director)).Where(id => id != actorUserId);
        await SendCoreAsync(directors, new NotificationDraft(
            T.TemplatePaymentRecorded,
            "واریزی جدید ثبت شد",
            NotificationText.Join(
                amount,
                payer?.FullName,
                payer?.Phone ?? payer?.Email,
                placement is null ? null : $"کلاس: {placement.Class}",
                placement?.Course is null ? null : $"دوره: {placement.Course}",
                PaymentMethodName(payment.Method),
                string.IsNullOrWhiteSpace(payment.ReferenceCode) ? null : $"پیگیری {payment.ReferenceCode}"),
            T.EntityPaymentRecord,
            payment.Id,
            "/dashboard/revenue"));

        await SendCoreAsync([invoice.StudentUserId], new NotificationDraft(
            T.TemplatePaymentReceipt,
            "پرداخت شما ثبت شد",
            NotificationText.Join(
                amount,
                placement?.Class,
                invoice.RemainingAmount > 0
                    ? $"مانده: {NotificationText.Money(invoice.RemainingAmount, invoice.Currency)}"
                    : "تسویه شد"),
            T.EntityPaymentRecord,
            payment.Id,
            "/dashboard/invoices"));
    });

    public Task InvoiceIssuedAsync(Invoice invoice, string? classTitle) => Guard(() =>
        SendCoreAsync([invoice.StudentUserId], new NotificationDraft(
            T.TemplateInvoiceIssued,
            "فاکتور جدید برای شما صادر شد",
            NotificationText.Join(
                classTitle,
                NotificationText.Money(invoice.NetAmount, invoice.Currency),
                $"سررسید {NotificationText.Date(invoice.DueDate)}"),
            T.EntityInvoice,
            invoice.Id,
            "/dashboard/invoices")));

    private static string PaymentMethodName(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "نقدی",
        PaymentMethod.Card => "کارت",
        PaymentMethod.Transfer => "واریز بانکی",
        PaymentMethod.OnlineGateway => "درگاه آنلاین",
        _ => method.ToString()
    };

    // ─── Enrollment ─────────────────────────────────────────────────────────

    public Task StudentEnrolledAsync(ClassEnrollment enrollment, CourseClass courseClass, string studentName) => Guard(async () =>
    {
        await SendCoreAsync([enrollment.StudentUserId], new NotificationDraft(
            T.TemplateEnrollmentStatus,
            enrollment.Status == EnrollmentStatus.PendingPayment ? "ثبت‌نام شما انجام شد؛ در انتظار پرداخت" : "ثبت‌نام شما انجام شد",
            courseClass.Title,
            T.EntityClassEnrollment,
            enrollment.Id,
            enrollment.Status == EnrollmentStatus.PendingPayment ? "/dashboard/invoices" : "/dashboard"));
        await TeacherStudentJoinedAsync(enrollment.Id, courseClass, studentName);
    });

    public Task EnrollmentStatusChangedAsync(ClassEnrollment enrollment, EnrollmentTransitionAction action, int? actorUserId) => Guard(async () =>
    {
        var title = action switch
        {
            EnrollmentTransitionAction.Activate => "ثبت‌نام شما فعال شد",
            EnrollmentTransitionAction.Resume => "ثبت‌نام شما دوباره فعال شد",
            EnrollmentTransitionAction.Suspend => "ثبت‌نام شما معلق شد",
            EnrollmentTransitionAction.Drop => "انصراف شما از کلاس ثبت شد",
            EnrollmentTransitionAction.Complete => "کلاس شما به پایان رسید",
            _ => null
        };
        if (title is null)
            return;

        if (enrollment.StudentUserId != actorUserId)
        {
            await SendCoreAsync([enrollment.StudentUserId], new NotificationDraft(
                T.TemplateEnrollmentStatus, title, enrollment.Class.Title,
                T.EntityClassEnrollment, enrollment.Id, "/dashboard", Repeat: true));
        }

        if (action == EnrollmentTransitionAction.Drop && enrollment.Class.TeacherUserId is int teacherId && teacherId != actorUserId)
        {
            await SendCoreAsync([teacherId], new NotificationDraft(
                T.TemplateStudentLeft,
                "زبان‌آموزی از کلاس شما انصراف داد",
                NotificationText.Join((enrollment.Student.FirstName + " " + enrollment.Student.LastName), enrollment.Class.Title),
                T.EntityClassEnrollment,
                enrollment.Id,
                "/dashboard"));
        }
    });

    public Task EnrollmentTransferredAsync(ClassEnrollment target, CourseClass targetClass, string studentName) => Guard(async () =>
    {
        await SendCoreAsync([target.StudentUserId], new NotificationDraft(
            T.TemplateEnrollmentStatus, "به کلاس جدید منتقل شدید", targetClass.Title,
            T.EntityClassEnrollment, target.Id, "/dashboard"));
        await TeacherStudentJoinedAsync(target.Id, targetClass, studentName);
    });

    private Task TeacherStudentJoinedAsync(int enrollmentId, CourseClass courseClass, string studentName) =>
        courseClass.TeacherUserId is int teacherId
            ? SendCoreAsync([teacherId], new NotificationDraft(
                T.TemplateStudentJoined,
                "زبان‌آموز جدید در کلاس شما",
                NotificationText.Join(studentName, courseClass.Title),
                T.EntityClassEnrollment,
                enrollmentId,
                "/dashboard"))
            : Task.CompletedTask;

    public Task ClassAssignedToTeacherAsync(int classId, string classTitle, int? teacherUserId) => Guard(() =>
        teacherUserId is int teacherId
            ? SendCoreAsync([teacherId], new NotificationDraft(
                T.TemplateClassAssigned, "کلاس جدیدی به شما واگذار شد", classTitle,
                T.EntityCourseClass, classId, "/dashboard"))
            : Task.CompletedTask);

    // ─── Sessions ───────────────────────────────────────────────────────────

    /// <summary>The room is open: one tap on the device takes the student straight into the class.</summary>
    public Task LiveClassStartedAsync(LiveSession session, CourseClass courseClass) => Guard(async () =>
        await SendCoreAsync(await ClassStudentsAsync(courseClass.Id, activeOnly: true), new NotificationDraft(
            T.TemplateSessionLive,
            "کلاس شروع شد",
            $"{courseClass.Title} همین حالا شروع شد.",
            T.EntityLiveSession,
            session.Id,
            $"/classroom/{session.Id}",
            Urgent: true,
            ActionLabel: "ورود به کلاس")));

    public Task SessionCancelledAsync(ClassSessionOccurrence occurrence, int actorUserId) => Guard(async () =>
    {
        var recipients = await ClassStudentsAsync(occurrence.ClassId);
        if (occurrence.Class.TeacherUserId is int teacherId && teacherId != actorUserId)
            recipients.Add(teacherId);
        await SendCoreAsync(recipients, new NotificationDraft(
            T.TemplateSessionCancelled,
            "جلسهٔ کلاس لغو شد",
            NotificationText.Join(occurrence.Class.Title, NotificationText.When(occurrence.StartsAtUtc)),
            T.EntityClassSessionOccurrence,
            occurrence.Id,
            "/dashboard/calendar",
            Urgent: true));
    });

    public Task MakeupSessionAddedAsync(ClassSessionOccurrence occurrence, CourseClass courseClass, int actorUserId) => Guard(async () =>
    {
        var recipients = await ClassStudentsAsync(courseClass.Id);
        if (courseClass.TeacherUserId is int teacherId && teacherId != actorUserId)
            recipients.Add(teacherId);
        await SendCoreAsync(recipients, new NotificationDraft(
            T.TemplateSessionMakeup,
            "جلسهٔ جبرانی اضافه شد",
            NotificationText.Join(courseClass.Title, NotificationText.When(occurrence.StartsAtUtc)),
            T.EntityClassSessionOccurrence,
            occurrence.Id,
            "/dashboard/calendar"));
    });

    public Task MarkedAbsentAsync(int attendanceRecordId, int studentUserId, ClassSessionOccurrence occurrence) => Guard(() =>
        SendCoreAsync([studentUserId], new NotificationDraft(
            T.TemplateAttendanceAbsent,
            "برای شما غیبت ثبت شد",
            NotificationText.Join(occurrence.Class.Title, NotificationText.When(occurrence.StartsAtUtc)),
            T.EntityAttendanceRecord,
            attendanceRecordId,
            "/dashboard/calendar")));

    // ─── Homework, quizzes, certificates ────────────────────────────────────

    public Task AssignmentCreatedAsync(ClassAssignment assignment, string classTitle) => Guard(async () =>
        await SendCoreAsync(await ClassStudentsAsync(assignment.ClassId, activeOnly: true), new NotificationDraft(
            T.TemplateAssignmentCreated,
            "تکلیف جدید",
            NotificationText.Join(classTitle, assignment.Title, $"مهلت {NotificationText.When(assignment.DueAtUtc)}"),
            T.EntityClassAssignment,
            assignment.Id,
            "/dashboard/homework")));

    public Task AssignmentGradedAsync(AssignmentSubmission submission, ClassAssignment assignment) => Guard(() =>
        SendCoreAsync([submission.StudentUserId], new NotificationDraft(
            T.TemplateAssignmentGraded,
            "تکلیف شما نمره گرفت",
            NotificationText.Join(
                assignment.Title,
                submission.Score is int score
                    ? $"نمره {NotificationText.Number(score)} از {NotificationText.Number(assignment.MaxScore)}"
                    : null),
            T.EntityAssignmentSubmission,
            submission.Id,
            "/dashboard/homework",
            Repeat: true)));

    /// <summary>One device notification per assignment, replaced as students hand in, so a class doesn't buzz ten times.</summary>
    public Task AssignmentSubmittedAsync(AssignmentSubmission submission, ClassAssignment assignment, CourseClass courseClass, string studentName) => Guard(() =>
        courseClass.TeacherUserId is int teacherId
            ? SendCoreAsync([teacherId], new NotificationDraft(
                T.TemplateAssignmentSubmitted,
                "تکلیف جدید برای تصحیح",
                NotificationText.Join(studentName, assignment.Title, courseClass.Title),
                T.EntityAssignmentSubmission,
                submission.Id,
                $"/dashboard/classes/{courseClass.Id}/assignments/{assignment.Id}/grade",
                Tag: $"submissions-{assignment.Id}",
                Repeat: true))
            : Task.CompletedTask);

    public Task QuizPublishedAsync(ClassQuiz quiz, string classTitle) => Guard(async () =>
        await SendCoreAsync(await ClassStudentsAsync(quiz.ClassId, activeOnly: true), new NotificationDraft(
            T.TemplateQuizPublished,
            "آزمون جدید",
            NotificationText.Join(classTitle, quiz.Title),
            T.EntityClassQuiz,
            quiz.Id,
            $"/dashboard/classes/{quiz.ClassId}/learn")));

    public Task CertificateIssuedAsync(int certificateId, string serial, int studentUserId, string? classTitle) => Guard(() =>
        SendCoreAsync([studentUserId], new NotificationDraft(
            T.TemplateCertificateIssued,
            "گواهی شما صادر شد",
            NotificationText.Join(classTitle, serial),
            T.EntityCertificate,
            certificateId,
            $"/verify?serial={Uri.EscapeDataString(serial)}")));

    // ─── Operations ─────────────────────────────────────────────────────────

    public Task ScheduledBackupFailedAsync(DateTime nowUtc) => Guard(async () =>
        await SendCoreAsync(await UsersInRoleAsync(RoleNames.Director), new NotificationDraft(
            T.TemplateBackupFailed,
            "پشتیبان‌گیری خودکار انجام نشد",
            "صفحهٔ پشتیبان‌گیری را بررسی کنید.",
            T.EntityDay,
            DayKey(nowUtc),
            "/dashboard/backup",
            Urgent: true)));

    /// <summary>A positive id for "this Tehran day", so a daily notification goes out once.</summary>
    public static int DayKey(DateTime nowUtc)
    {
        var local = NotificationText.ToTehran(nowUtc);
        return local.Year * 10000 + local.Month * 100 + local.Day;
    }
}
