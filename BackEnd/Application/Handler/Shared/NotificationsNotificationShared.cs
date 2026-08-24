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

internal static class NotificationFanOut
{
    public static async Task NotifyClassAnnouncementAsync(
        IUnitOfWork db,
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
                    $"╪º╪╣┘ä╪º┘å ┌⌐┘ä╪º╪│ {courseClass.Title}",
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
        IUnitOfWork db,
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

            var classTitle = occurrence.Class?.Title ?? "┌⌐┘ä╪º╪│";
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
                    "╪¼┘ä╪│┘ç┘ö ┘å╪▓╪»█î┌⌐",
                    $"{classTitle} ┬╖ {startsLocal}",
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
        IUnitOfWork db,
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

            var classTitle = assignment.Class?.Title ?? "┌⌐┘ä╪º╪│";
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
                    "┘à┘ç┘ä╪¬ ╪¬┌⌐┘ä█î┘ü ┘å╪▓╪»█î┌⌐",
                    $"{classTitle} ┬╖ {assignment.Title} ┬╖ {dueLocal}",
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

    /// <summary>P066 ΓÇö remind students about unpaid invoices due within lead days (includes overdue).</summary>
    public static async Task EnsureInvoiceDebtReminderAsync(
        IUnitOfWork db,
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

            var classTitle = invoice.Enrollment?.Class?.Title ?? "╪┤┘ç╪▒█î┘ç";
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
                    "█î╪º╪»╪ó┘ê╪▒█î ╪¿╪»┘ç█î",
                    $"{classTitle} ┬╖ ┘à╪º┘å╪»┘ç {remaining} ╪▒█î╪º┘ä ┬╖ ╪│╪▒╪▒╪│█î╪» {dueText}",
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
        IUnitOfWork db,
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
        IUnitOfWork db,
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

            var classTitle = occurrence.Class?.Title ?? "┌⌐┘ä╪º╪│";
            var startsUtc = occurrence.StartsAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";
            var subject = $"█î╪º╪»╪ó┘ê╪▒█î ╪¼┘ä╪│┘ç ΓÇö {classTitle}";
            var calendarHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "┘ê╪º╪▒╪» ╪»╪º╪┤╪¿┘ê╪▒╪» ╪┤┘ê█î╪» ┘ê ╪¬┘é┘ê█î┘à ╪▒╪º ╪¿╪¿█î┘å█î╪»."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/calendar";
            var plain = $"╪¼┘ä╪│┘ç┘ö {classTitle} ╪»╪▒ {startsUtc} ╪¿╪▒┌»╪▓╪º╪▒ ┘à█îΓÇî╪┤┘ê╪».\n{calendarHint}";
            var html = $"""
                <p>╪¼┘ä╪│┘ç┘ö <strong>{classTitle}</strong> ╪»╪▒ <strong>{startsUtc}</strong> ╪¿╪▒┌»╪▓╪º╪▒ ┘à█îΓÇî╪┤┘ê╪».</p>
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
        IUnitOfWork db,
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

            var classTitle = assignment.Class?.Title ?? "┌⌐┘ä╪º╪│";
            var dueUtc = assignment.DueAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC";
            var subject = $"┘à┘ç┘ä╪¬ ╪¬┌⌐┘ä█î┘ü ┘å╪▓╪»█î┌⌐ ΓÇö {assignment.Title}";
            var inboxHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "┘ê╪º╪▒╪» ╪»╪º╪┤╪¿┘ê╪▒╪» ╪┤┘ê█î╪» ┘ê ╪╡┘å╪»┘ê┘é ╪¬┌⌐╪º┘ä█î┘ü ╪▒╪º ╪¿╪¿█î┘å█î╪»."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/homework";
            var plain = $"┘à┘ç┘ä╪¬ ┬½{assignment.Title}┬╗ ┌⌐┘ä╪º╪│ {classTitle} ╪»╪▒ {dueUtc} ╪º╪│╪¬.\n{inboxHint}";
            var html = $"""
                <p>┘à┘ç┘ä╪¬ ╪¬┌⌐┘ä█î┘ü <strong>{assignment.Title}</strong> ┌⌐┘ä╪º╪│ <strong>{classTitle}</strong> ╪»╪▒ <strong>{dueUtc}</strong> ╪º╪│╪¬.</p>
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
        IUnitOfWork db,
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

            var classTitle = invoice.Enrollment?.Class?.Title ?? "╪┤┘ç╪▒█î┘ç";
            var remaining = invoice.RemainingAmount.ToString("0");
            var dueText = invoice.DueDate.ToString("yyyy-MM-dd");
            var subject = $"█î╪º╪»╪ó┘ê╪▒█î ╪¿╪»┘ç█î ΓÇö {classTitle}";
            var inboxHint = string.IsNullOrWhiteSpace(smtpOptions.SiteUrl)
                ? "┘ê╪º╪▒╪» ╪»╪º╪┤╪¿┘ê╪▒╪» ╪┤┘ê█î╪» ┘ê ╪╡┘ü╪¡┘ç ┘ü╪º┌⌐╪¬┘ê╪▒┘ç╪º ╪▒╪º ╪¿╪¿█î┘å█î╪»."
                : $"{smtpOptions.SiteUrl.TrimEnd('/')}/dashboard/invoices";
            var plain =
                $"┘ü╪º┌⌐╪¬┘ê╪▒ ┌⌐┘ä╪º╪│ {classTitle} ┘à╪º┘å╪»┘ç {remaining} ╪▒█î╪º┘ä ╪»╪º╪▒╪». ╪│╪▒╪▒╪│█î╪»: {dueText}.\n{inboxHint}";
            var html = $"""
                <p>┘ü╪º┌⌐╪¬┘ê╪▒ ┌⌐┘ä╪º╪│ <strong>{classTitle}</strong> ┘à╪º┘å╪»┘ç <strong>{remaining} ╪▒█î╪º┘ä</strong> ╪»╪º╪▒╪».</p>
                <p>╪│╪▒╪▒╪│█î╪»: <strong>{dueText}</strong></p>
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


