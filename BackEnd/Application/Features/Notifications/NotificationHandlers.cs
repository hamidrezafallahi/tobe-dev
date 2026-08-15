using System.Text.Json;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Common.Settings;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Notifications;

public record GetMyNotificationsQuery(int UserId) : IRequest<ServiceResult<InAppNotificationSummaryDto>>;

public class GetMyNotificationsQueryHandler(
    IAppDbContext db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions)
    : IRequestHandler<GetMyNotificationsQuery, ServiceResult<InAppNotificationSummaryDto>>
{
    public async Task<ServiceResult<InAppNotificationSummaryDto>> Handle(
        GetMyNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<InAppNotificationSummaryDto>.NotFound("User not found.");

        await NotificationSync.EnsureSessionSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureAssignmentDueSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureInvoiceDebtReminderAsync(db, user, cancellationToken);
        await NotificationEmailSync.EnsureSessionSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureAssignmentDueSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureInvoiceDebtReminderEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);

        var items = await db.InAppNotifications
            .Where(n => n.UserId == request.UserId)
            .OrderByDescending(n => n.SentAt)
            .Take(50)
            .Select(n => new InAppNotificationDto(
                n.Id,
                n.TemplateKey,
                n.Title,
                n.Body,
                n.PayloadJson,
                n.RelatedEntityType,
                n.RelatedEntityId,
                n.SentAt,
                n.ReadAt,
                n.ReadAt != null))
            .ToListAsync(cancellationToken);

        var unread = await db.InAppNotifications
            .CountAsync(n => n.UserId == request.UserId && n.ReadAt == null, cancellationToken);

        return ServiceResult<InAppNotificationSummaryDto>.Ok(new InAppNotificationSummaryDto(items, unread));
    }
}

public record GetUnreadNotificationCountQuery(int UserId) : IRequest<ServiceResult<NotificationUnreadCountDto>>;

public class GetUnreadNotificationCountQueryHandler(
    IAppDbContext db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions)
    : IRequestHandler<GetUnreadNotificationCountQuery, ServiceResult<NotificationUnreadCountDto>>
{
    public async Task<ServiceResult<NotificationUnreadCountDto>> Handle(
        GetUnreadNotificationCountQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<NotificationUnreadCountDto>.NotFound("User not found.");

        await NotificationSync.EnsureSessionSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureAssignmentDueSoonAsync(db, user, cancellationToken);
        await NotificationSync.EnsureInvoiceDebtReminderAsync(db, user, cancellationToken);
        await NotificationEmailSync.EnsureSessionSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureAssignmentDueSoonEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);
        await NotificationEmailSync.EnsureInvoiceDebtReminderEmailsAsync(
            db, user, emailSender, smtpOptions.Value, cancellationToken);

        var count = await db.InAppNotifications
            .CountAsync(n => n.UserId == request.UserId && n.ReadAt == null, cancellationToken);
        return ServiceResult<NotificationUnreadCountDto>.Ok(new NotificationUnreadCountDto(count));
    }
}

public record MarkNotificationReadCommand(int NotificationId, int UserId)
    : IRequest<ServiceResult<InAppNotificationDto>>;

public class MarkNotificationReadCommandHandler(IAppDbContext db)
    : IRequestHandler<MarkNotificationReadCommand, ServiceResult<InAppNotificationDto>>
{
    public async Task<ServiceResult<InAppNotificationDto>> Handle(
        MarkNotificationReadCommand request,
        CancellationToken cancellationToken)
    {
        var notification = await db.InAppNotifications
            .FirstOrDefaultAsync(n => n.Id == request.NotificationId && n.UserId == request.UserId,
                cancellationToken);
        if (notification is null)
            return ServiceResult<InAppNotificationDto>.NotFound("Notification not found.");

        notification.MarkRead(request.UserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<InAppNotificationDto>.Ok(NotificationMap.Map(notification));
    }
}

public record MarkAllNotificationsReadCommand(int UserId) : IRequest<ServiceResult<NotificationUnreadCountDto>>;

public class MarkAllNotificationsReadCommandHandler(IAppDbContext db)
    : IRequestHandler<MarkAllNotificationsReadCommand, ServiceResult<NotificationUnreadCountDto>>
{
    public async Task<ServiceResult<NotificationUnreadCountDto>> Handle(
        MarkAllNotificationsReadCommand request,
        CancellationToken cancellationToken)
    {
        var unread = await db.InAppNotifications
            .Where(n => n.UserId == request.UserId && n.ReadAt == null)
            .ToListAsync(cancellationToken);
        foreach (var item in unread)
            item.MarkRead(request.UserId);
        if (unread.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<NotificationUnreadCountDto>.Ok(new NotificationUnreadCountDto(unread.Count));
    }
}

internal static class NotificationFanOut
{
    public static async Task NotifyClassAnnouncementAsync(
        IAppDbContext db,
        ClassAnnouncement announcement,
        CourseClass courseClass,
        CancellationToken cancellationToken)
    {
        var studentIds = await db.ClassEnrollments
            .Where(e => e.ClassId == announcement.ClassId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended))
            .Select(e => e.StudentUserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (studentIds.Count == 0)
            return;

        var existingUserIds = await db.InAppNotifications
            .Where(n => n.TemplateKey == InAppNotification.TemplateClassAnnouncement
                && n.RelatedEntityType == InAppNotification.EntityClassAnnouncement
                && n.RelatedEntityId == announcement.Id
                && studentIds.Contains(n.UserId))
            .Select(n => n.UserId)
            .ToListAsync(cancellationToken);
        var pending = studentIds.Except(existingUserIds).ToList();
        if (pending.Count == 0)
            return;

        var preview = announcement.Body.Length <= 120
            ? announcement.Body
            : $"{announcement.Body[..117]}...";
        var payload = JsonSerializer.Serialize(new
        {
            classId = announcement.ClassId,
            announcementId = announcement.Id
        });

        foreach (var studentUserId in pending)
        {
            try
            {
                db.InAppNotifications.Add(InAppNotification.CreateInApp(
                    studentUserId,
                    InAppNotification.TemplateClassAnnouncement,
                    $"اعلان کلاس {courseClass.Title}",
                    preview,
                    InAppNotification.EntityClassAnnouncement,
                    announcement.Id,
                    payload));
            }
            catch (DomainException)
            {
                // skip invalid row
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

internal static class NotificationSync
{
    public const int SessionSoonHours = 24;
    public const int DebtReminderLeadDays = 7;

    public static async Task EnsureSessionSoonAsync(
        IAppDbContext db,
        User user,
        CancellationToken cancellationToken)
    {
        var classIds = await ResolveClassIdsAsync(db, user, cancellationToken);
        if (classIds.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var horizon = now.AddHours(SessionSoonHours);

        var upcoming = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .Where(o => classIds.Contains(o.ClassId)
                && o.StartsAtUtc >= now
                && o.StartsAtUtc <= horizon
                && (o.Status == OccurrenceStatus.Scheduled || o.Status == OccurrenceStatus.Live))
            .ToListAsync(cancellationToken);
        if (upcoming.Count == 0)
            return;

        var occurrenceIds = upcoming.Select(o => o.Id).ToList();
        var existingIds = await db.InAppNotifications
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateSessionSoon
                && n.RelatedEntityType == InAppNotification.EntityClassSessionOccurrence
                && occurrenceIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var existingSet = existingIds.ToHashSet();

        var createdAny = false;
        foreach (var occurrence in upcoming)
        {
            if (existingSet.Contains(occurrence.Id))
                continue;

            var classTitle = occurrence.Class?.Title ?? "کلاس";
            var payload = JsonSerializer.Serialize(new
            {
                classId = occurrence.ClassId,
                occurrenceId = occurrence.Id,
                startsAtUtc = occurrence.StartsAtUtc
            });
            var startsLocal = occurrence.StartsAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";

            try
            {
                db.InAppNotifications.Add(InAppNotification.CreateInApp(
                    user.Id,
                    InAppNotification.TemplateSessionSoon,
                    "جلسهٔ نزدیک",
                    $"{classTitle} · {startsLocal}",
                    InAppNotification.EntityClassSessionOccurrence,
                    occurrence.Id,
                    payload));
                createdAny = true;
            }
            catch (DomainException)
            {
                // skip invalid row
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task EnsureAssignmentDueSoonAsync(
        IAppDbContext db,
        User user,
        CancellationToken cancellationToken)
    {
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return;

        var classIds = await ResolveClassIdsAsync(db, user, cancellationToken);
        if (classIds.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var horizon = now.AddHours(SessionSoonHours);

        var dueSoon = await db.ClassAssignments
            .Include(a => a.Class)
            .Where(a => classIds.Contains(a.ClassId)
                && a.DueAtUtc >= now
                && a.DueAtUtc <= horizon)
            .ToListAsync(cancellationToken);
        if (dueSoon.Count == 0)
            return;

        var assignmentIds = dueSoon.Select(a => a.Id).ToList();
        var turnedInIds = await db.AssignmentSubmissions
            .Where(s => s.StudentUserId == user.Id
                && assignmentIds.Contains(s.AssignmentId)
                && (s.Status == SubmissionStatus.Submitted
                    || s.Status == SubmissionStatus.Returned
                    || s.Status == SubmissionStatus.Resubmitted))
            .Select(s => s.AssignmentId)
            .ToListAsync(cancellationToken);
        var turnedIn = turnedInIds.ToHashSet();

        var existingIds = await db.InAppNotifications
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateAssignmentDueSoon
                && n.RelatedEntityType == InAppNotification.EntityClassAssignment
                && assignmentIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var existingSet = existingIds.ToHashSet();

        var createdAny = false;
        foreach (var assignment in dueSoon)
        {
            if (existingSet.Contains(assignment.Id) || turnedIn.Contains(assignment.Id))
                continue;

            var classTitle = assignment.Class?.Title ?? "کلاس";
            var dueLocal = assignment.DueAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";
            var payload = JsonSerializer.Serialize(new
            {
                classId = assignment.ClassId,
                assignmentId = assignment.Id,
                dueAtUtc = assignment.DueAtUtc
            });

            try
            {
                db.InAppNotifications.Add(InAppNotification.CreateInApp(
                    user.Id,
                    InAppNotification.TemplateAssignmentDueSoon,
                    "مهلت تکلیف نزدیک",
                    $"{classTitle} · {assignment.Title} · {dueLocal}",
                    InAppNotification.EntityClassAssignment,
                    assignment.Id,
                    payload));
                createdAny = true;
            }
            catch (DomainException)
            {
                // skip invalid row
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>P066 — remind students about unpaid invoices due within lead days (includes overdue).</summary>
    public static async Task EnsureInvoiceDebtReminderAsync(
        IAppDbContext db,
        User user,
        CancellationToken cancellationToken)
    {
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await InvoiceOverdueSweep.ApplyAsync(db, today, cancellationToken);

        var leadEnd = today.AddDays(DebtReminderLeadDays);
        var candidates = await db.Invoices
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.Payments)
            .Where(i => i.StudentUserId == user.Id
                && (i.Status == InvoiceStatus.Issued
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue)
                && i.DueDate <= leadEnd)
            .ToListAsync(cancellationToken);

        var due = candidates.Where(i => i.RemainingAmount > 0).ToList();
        if (due.Count == 0)
            return;

        var invoiceIds = due.Select(i => i.Id).ToList();
        var existingIds = await db.InAppNotifications
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateInvoiceDebtReminder
                && n.RelatedEntityType == InAppNotification.EntityInvoice
                && invoiceIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var existingSet = existingIds.ToHashSet();

        var createdAny = false;
        foreach (var invoice in due)
        {
            if (existingSet.Contains(invoice.Id))
                continue;

            var classTitle = invoice.Enrollment?.Class?.Title ?? "شهریه";
            var remaining = invoice.RemainingAmount.ToString("0");
            var dueText = invoice.DueDate.ToString("yyyy-MM-dd");
            var payload = JsonSerializer.Serialize(new
            {
                invoiceId = invoice.Id,
                classId = invoice.Enrollment?.ClassId,
                dueDate = dueText,
                remainingAmount = invoice.RemainingAmount,
                status = invoice.Status.ToString()
            });

            try
            {
                db.InAppNotifications.Add(InAppNotification.CreateInApp(
                    user.Id,
                    InAppNotification.TemplateInvoiceDebtReminder,
                    "یادآوری بدهی",
                    $"{classTitle} · مانده {remaining} ریال · سررسید {dueText}",
                    InAppNotification.EntityInvoice,
                    invoice.Id,
                    payload));
                createdAny = true;
            }
            catch (DomainException)
            {
                // skip invalid row
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }

    internal static async Task<List<int>> ResolveClassIdsAsync(
        IAppDbContext db,
        User user,
        CancellationToken cancellationToken)
    {
        var role = user.Role.Name;
        var classQuery = db.CourseClasses.AsQueryable();
        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            classQuery = classQuery.Where(c => c.Enrollments.Any(e =>
                e.StudentUserId == user.Id
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended)));
        }
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
        {
            classQuery = classQuery.Where(c => c.TeacherUserId == user.Id);
        }

        return await classQuery.Select(c => c.Id).ToListAsync(cancellationToken);
    }
}

internal static class NotificationEmailSync
{
    public static async Task EnsureSessionSoonEmailsAsync(
        IAppDbContext db,
        User user,
        IEmailSender emailSender,
        SmtpOptions smtpOptions,
        CancellationToken cancellationToken)
    {
        if (!smtpOptions.Enabled || string.IsNullOrWhiteSpace(user.Email))
            return;

        var classIds = await NotificationSync.ResolveClassIdsAsync(db, user, cancellationToken);
        if (classIds.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var horizon = now.AddHours(NotificationSync.SessionSoonHours);

        var upcoming = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .Where(o => classIds.Contains(o.ClassId)
                && o.StartsAtUtc >= now
                && o.StartsAtUtc <= horizon
                && (o.Status == OccurrenceStatus.Scheduled || o.Status == OccurrenceStatus.Live))
            .ToListAsync(cancellationToken);
        if (upcoming.Count == 0)
            return;

        var occurrenceIds = upcoming.Select(o => o.Id).ToList();
        var alreadySent = await db.EmailNotificationLogs
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateSessionSoon
                && n.RelatedEntityType == InAppNotification.EntityClassSessionOccurrence
                && occurrenceIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var sentSet = alreadySent.ToHashSet();

        var createdAny = false;
        foreach (var occurrence in upcoming)
        {
            if (sentSet.Contains(occurrence.Id))
                continue;

            var classTitle = occurrence.Class?.Title ?? "کلاس";
            var startsUtc = occurrence.StartsAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";
            var subject = $"یادآوری جلسه — {classTitle}";
            var calendarHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "وارد داشبورد شوید و تقویم را ببینید."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/calendar";
            var plain = $"جلسهٔ {classTitle} در {startsUtc} برگزار می‌شود.\n{calendarHint}";
            var html = $"""
                <p>جلسهٔ <strong>{classTitle}</strong> در <strong>{startsUtc}</strong> برگزار می‌شود.</p>
                <p>{calendarHint}</p>
                """;

            try
            {
                await emailSender.SendAsync(new EmailMessage(user.Email, subject, html, plain), cancellationToken);
                db.EmailNotificationLogs.Add(EmailNotificationLog.Create(
                    user.Id,
                    InAppNotification.TemplateSessionSoon,
                    InAppNotification.EntityClassSessionOccurrence,
                    occurrence.Id,
                    user.Email,
                    subject));
                createdAny = true;
            }
            catch
            {
                // SMTP failure must not block in-app notifications or API responses.
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task EnsureAssignmentDueSoonEmailsAsync(
        IAppDbContext db,
        User user,
        IEmailSender emailSender,
        SmtpOptions smtpOptions,
        CancellationToken cancellationToken)
    {
        if (!smtpOptions.Enabled || string.IsNullOrWhiteSpace(user.Email))
            return;
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return;

        var classIds = await NotificationSync.ResolveClassIdsAsync(db, user, cancellationToken);
        if (classIds.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var horizon = now.AddHours(NotificationSync.SessionSoonHours);

        var dueSoon = await db.ClassAssignments
            .Include(a => a.Class)
            .Where(a => classIds.Contains(a.ClassId)
                && a.DueAtUtc >= now
                && a.DueAtUtc <= horizon)
            .ToListAsync(cancellationToken);
        if (dueSoon.Count == 0)
            return;

        var assignmentIds = dueSoon.Select(a => a.Id).ToList();
        var turnedInIds = await db.AssignmentSubmissions
            .Where(s => s.StudentUserId == user.Id
                && assignmentIds.Contains(s.AssignmentId)
                && (s.Status == SubmissionStatus.Submitted
                    || s.Status == SubmissionStatus.Returned
                    || s.Status == SubmissionStatus.Resubmitted))
            .Select(s => s.AssignmentId)
            .ToListAsync(cancellationToken);
        var turnedIn = turnedInIds.ToHashSet();

        var alreadySent = await db.EmailNotificationLogs
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateAssignmentDueSoon
                && n.RelatedEntityType == InAppNotification.EntityClassAssignment
                && assignmentIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var sentSet = alreadySent.ToHashSet();

        var createdAny = false;
        foreach (var assignment in dueSoon)
        {
            if (sentSet.Contains(assignment.Id) || turnedIn.Contains(assignment.Id))
                continue;

            var classTitle = assignment.Class?.Title ?? "کلاس";
            var dueUtc = assignment.DueAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";
            var subject = $"مهلت تکلیف نزدیک — {assignment.Title}";
            var inboxHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "وارد داشبورد شوید و صندوق تکالیف را ببینید."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/homework";
            var plain = $"مهلت «{assignment.Title}» کلاس {classTitle} در {dueUtc} است.\n{inboxHint}";
            var html = $"""
                <p>مهلت تکلیف <strong>{assignment.Title}</strong> کلاس <strong>{classTitle}</strong> در <strong>{dueUtc}</strong> است.</p>
                <p>{inboxHint}</p>
                """;

            try
            {
                await emailSender.SendAsync(new EmailMessage(user.Email, subject, html, plain), cancellationToken);
                db.EmailNotificationLogs.Add(EmailNotificationLog.Create(
                    user.Id,
                    InAppNotification.TemplateAssignmentDueSoon,
                    InAppNotification.EntityClassAssignment,
                    assignment.Id,
                    user.Email,
                    subject));
                createdAny = true;
            }
            catch
            {
                // SMTP failure must not block in-app notifications or API responses.
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task EnsureInvoiceDebtReminderEmailsAsync(
        IAppDbContext db,
        User user,
        IEmailSender emailSender,
        SmtpOptions smtpOptions,
        CancellationToken cancellationToken)
    {
        if (!smtpOptions.Enabled || string.IsNullOrWhiteSpace(user.Email))
            return;
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await InvoiceOverdueSweep.ApplyAsync(db, today, cancellationToken);

        var leadEnd = today.AddDays(NotificationSync.DebtReminderLeadDays);
        var candidates = await db.Invoices
            .Include(i => i.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(i => i.Payments)
            .Where(i => i.StudentUserId == user.Id
                && (i.Status == InvoiceStatus.Issued
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue)
                && i.DueDate <= leadEnd)
            .ToListAsync(cancellationToken);

        var due = candidates.Where(i => i.RemainingAmount > 0).ToList();
        if (due.Count == 0)
            return;

        var invoiceIds = due.Select(i => i.Id).ToList();
        var alreadySent = await db.EmailNotificationLogs
            .Where(n => n.UserId == user.Id
                && n.TemplateKey == InAppNotification.TemplateInvoiceDebtReminder
                && n.RelatedEntityType == InAppNotification.EntityInvoice
                && invoiceIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        var sentSet = alreadySent.ToHashSet();

        var createdAny = false;
        foreach (var invoice in due)
        {
            if (sentSet.Contains(invoice.Id))
                continue;

            var classTitle = invoice.Enrollment?.Class?.Title ?? "شهریه";
            var remaining = invoice.RemainingAmount.ToString("0");
            var dueText = invoice.DueDate.ToString("yyyy-MM-dd");
            var subject = $"یادآوری بدهی — {classTitle}";
            var inboxHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "وارد داشبورد شوید و صفحه فاکتورها را ببینید."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/invoices";
            var plain =
                $"فاکتور کلاس {classTitle} مانده {remaining} ریال دارد. سررسید: {dueText}.\n{inboxHint}";
            var html = $"""
                <p>فاکتور کلاس <strong>{classTitle}</strong> مانده <strong>{remaining} ریال</strong> دارد.</p>
                <p>سررسید: <strong>{dueText}</strong></p>
                <p>{inboxHint}</p>
                """;

            try
            {
                await emailSender.SendAsync(new EmailMessage(user.Email, subject, html, plain), cancellationToken);
                db.EmailNotificationLogs.Add(EmailNotificationLog.Create(
                    user.Id,
                    InAppNotification.TemplateInvoiceDebtReminder,
                    InAppNotification.EntityInvoice,
                    invoice.Id,
                    user.Email,
                    subject));
                createdAny = true;
            }
            catch
            {
                // SMTP failure must not block in-app notifications or API responses.
            }
        }

        if (createdAny)
            await db.SaveChangesAsync(cancellationToken);
    }
}

internal static class NotificationMap
{
    public static InAppNotificationDto Map(InAppNotification n) => new(
        n.Id,
        n.TemplateKey,
        n.Title,
        n.Body,
        n.PayloadJson,
        n.RelatedEntityType,
        n.RelatedEntityId,
        n.SentAt,
        n.ReadAt,
        n.IsRead);
}
