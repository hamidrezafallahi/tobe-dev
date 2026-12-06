using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using T = LanguageInstitute.Domain.Entities.InAppNotification;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>
/// Reminders nobody has to open the site to get. Safe to run often: UserNotifier skips whoever was already told.
/// Everything that can wait respects waking hours; a class that should already be running does not.
/// </summary>
public sealed class NotificationSweeps(IUnitOfWork db, UserNotifier notifier)
{
    public const int WakingHourStart = 9;
    public const int WakingHourEnd = 21;
    public const int DigestHour = 9;

    public async Task RunAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var activeClasses = db.CourseClasses.Where(c => c.IsActive);
        var surveyedClasses = await db.MidcourseSurveys.AsNoTracking()
            .Where(s => activeClasses.Any(c => c.Id == s.ClassId)).Select(s => s.ClassId).ToListAsync(cancellationToken);
        foreach (var classId in surveyedClasses)
            await notifier.MidcourseSurveyAsync(classId, nowUtc);
        await ClassNotStartedAsync(nowUtc, cancellationToken);

        var localHour = NotificationText.ToTehran(nowUtc).Hour;
        if (localHour is < WakingHourStart or >= WakingHourEnd)
            return;

        await AssignmentsDueSoonAsync(nowUtc, cancellationToken);
        await InvoicesDueAsync(nowUtc, cancellationToken);
        await AttendanceNotTakenAsync(nowUtc, cancellationToken);
        if (localHour >= DigestHour)
            await DailyDigestAsync(nowUtc, cancellationToken);
    }

    /// <summary>An online class started 10+ minutes ago and its room is still closed: teacher and reception should know.</summary>
    private async Task ClassNotStartedAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var from = nowUtc.AddMinutes(-60);
        var to = nowUtc.AddMinutes(-10);
        var late = await db.ClassSessionOccurrences
            .Where(o => o.StartsAtUtc >= from
                && o.StartsAtUtc <= to
                && o.Status == OccurrenceStatus.Scheduled
                && o.LiveSessionId == null
                && o.Class.IsActive
                && o.Class.DeliveryMode != ClassDeliveryMode.InPerson
                && o.Class.Enrollments.Any(e => e.Status == EnrollmentStatus.Active))
            .Select(o => new { o.Id, o.StartsAtUtc, o.Class.Title, o.Class.TeacherUserId })
            .ToListAsync(cancellationToken);
        if (late.Count == 0)
            return;

        var reception = await notifier.ReceptionAsync();
        foreach (var session in late)
        {
            var recipients = new List<int>(reception);
            if (session.TeacherUserId is int teacherId)
                recipients.Add(teacherId);
            await notifier.SendAsync(recipients, new NotificationDraft(
                T.TemplateSessionNotStarted,
                "کلاس هنوز شروع نشده است",
                NotificationText.Join(session.Title, $"زمان شروع: {NotificationText.When(session.StartsAtUtc)}"),
                T.EntityClassSessionOccurrence,
                session.Id,
                "/dashboard",
                Urgent: true));
        }
    }

    private async Task AssignmentsDueSoonAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var horizon = nowUtc.AddHours(NotificationSync.SessionSoonHours);
        var due = await db.ClassAssignments
            .Where(a => a.DueAtUtc > nowUtc && a.DueAtUtc <= horizon)
            .Select(a => new { a.Id, a.ClassId, a.Title, a.DueAtUtc, ClassTitle = a.Class.Title })
            .ToListAsync(cancellationToken);

        foreach (var assignment in due)
        {
            var students = await notifier.ClassStudentsAsync(assignment.ClassId, activeOnly: true);
            var turnedIn = await db.AssignmentSubmissions
                .Where(s => s.AssignmentId == assignment.Id
                    && (s.Status == SubmissionStatus.Submitted
                        || s.Status == SubmissionStatus.Returned
                        || s.Status == SubmissionStatus.Resubmitted))
                .Select(s => s.StudentUserId)
                .ToListAsync(cancellationToken);
            await notifier.SendAsync(students.Except(turnedIn), new NotificationDraft(
                T.TemplateAssignmentDueSoon,
                "مهلت تکلیف نزدیک",
                NotificationText.Join(assignment.ClassTitle, assignment.Title, $"مهلت {NotificationText.When(assignment.DueAtUtc)}"),
                T.EntityClassAssignment,
                assignment.Id,
                "/dashboard/homework"));
        }
    }

    /// <summary>Once before the due date and once after it; invoices long overdue stay with reception's daily summary.</summary>
    private async Task InvoicesDueAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(NotificationText.ToTehran(nowUtc));
        var leadEnd = today.AddDays(NotificationSync.DebtReminderLeadDays);
        var overdueFloor = today.AddDays(-30);
        var invoices = await db.Invoices
            .Include(i => i.Payments)
            .Include(i => i.Enrollment!).ThenInclude(e => e.Class)
            .Where(i => (i.Status == InvoiceStatus.Issued
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue)
                && i.DueDate <= leadEnd
                && i.DueDate >= overdueFloor)
            .ToListAsync(cancellationToken);

        foreach (var invoice in invoices.Where(i => i.RemainingAmount > 0))
        {
            var overdue = invoice.DueDate < today;
            await notifier.SendAsync([invoice.StudentUserId], new NotificationDraft(
                overdue ? T.TemplateInvoiceOverdue : T.TemplateInvoiceDebtReminder,
                overdue ? "سررسید فاکتور شما گذشته است" : "یادآوری بدهی",
                NotificationText.Join(
                    invoice.Enrollment?.Class?.Title,
                    $"مانده {NotificationText.Money(invoice.RemainingAmount, invoice.Currency)}",
                    $"سررسید {NotificationText.Date(invoice.DueDate)}"),
                T.EntityInvoice,
                invoice.Id,
                "/dashboard/invoices"));
        }
    }

    private async Task AttendanceNotTakenAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var from = nowUtc.AddHours(-24);
        var to = nowUtc.AddHours(-1);
        var pending = await db.ClassSessionOccurrences
            .Where(o => o.EndsAtUtc >= from
                && o.EndsAtUtc <= to
                && o.Status != OccurrenceStatus.Cancelled
                && o.Class.TeacherUserId != null
                && o.Class.Enrollments.Any(e => e.Status == EnrollmentStatus.Active)
                && !db.AttendanceRecords.Any(a => a.OccurrenceId == o.Id))
            .Select(o => new { o.Id, o.StartsAtUtc, o.Class.Title, o.Class.TeacherUserId })
            .ToListAsync(cancellationToken);

        foreach (var session in pending)
        {
            await notifier.SendAsync([session.TeacherUserId!.Value], new NotificationDraft(
                T.TemplateAttendancePending,
                "حضور و غیاب ثبت نشده است",
                NotificationText.Join(session.Title, NotificationText.When(session.StartsAtUtc)),
                T.EntityClassSessionOccurrence,
                session.Id,
                $"/dashboard/attendance/{session.Id}"));
        }
    }

    /// <summary>One morning summary of open work instead of a stream of pushes about old items.</summary>
    private async Task DailyDigestAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var overdue = await db.Invoices.CountAsync(i => i.Status == InvoiceStatus.Overdue, cancellationToken);
        var requests = await db.PlacementRequests.CountAsync(r => r.Status == PlacementRequestStatus.New, cancellationToken);
        var contacts = await db.ContactRequests.CountAsync(c => !c.IsReviewed, cancellationToken);
        var reviews = await db.Reviews.CountAsync(r => r.Status == ReviewStatus.Pending, cancellationToken);
        if (overdue + requests + contacts + reviews == 0)
            return;

        var recipients = await notifier.UsersInRoleAsync(RoleNames.Staff);
        recipients.AddRange(await notifier.UsersInRoleAsync(RoleNames.Director));
        await notifier.SendAsync(recipients, new NotificationDraft(
            T.TemplateDailyDigest,
            "کارهای باز امروز",
            NotificationText.Join(
                Item(overdue, "فاکتور معوق"),
                Item(requests, "درخواست تعیین سطح"),
                Item(contacts, "درخواست تماس"),
                Item(reviews, "نظر در انتظار تأیید")),
            T.EntityDay,
            UserNotifier.DayKey(nowUtc),
            "/dashboard"));
    }

    private static string? Item(int count, string label) =>
        count > 0 ? $"{NotificationText.Number(count)} {label}" : null;
}
