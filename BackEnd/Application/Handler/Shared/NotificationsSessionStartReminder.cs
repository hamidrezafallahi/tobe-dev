using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>Tells a class's students and teacher, without anyone opening the site, that the class starts shortly.</summary>
public static class SessionStartReminder
{
    private const string Title = "کلاس به‌زودی شروع می‌شود";

    public static async Task SendDueAsync(
        IUnitOfWork db,
        INotificationQueue queue,
        DateTime nowUtc,
        int leadMinutes,
        CancellationToken cancellationToken)
    {
        var horizon = nowUtc.AddMinutes(leadMinutes);
        var due = await db.ClassSessionOccurrences
            .Include(o => o.Class)
            .Where(o => o.StartsAtUtc > nowUtc
                && o.StartsAtUtc <= horizon
                && (o.Status == OccurrenceStatus.Scheduled || o.Status == OccurrenceStatus.Live))
            .ToListAsync(cancellationToken);
        if (due.Count == 0)
            return;

        var dueIds = due.Select(o => o.Id).ToList();
        var alreadySent = (await db.InAppNotifications
            .Where(n => n.TemplateKey == InAppNotification.TemplateSessionStartingSoon
                && n.RelatedEntityType == InAppNotification.EntityClassSessionOccurrence
                && dueIds.Contains(n.RelatedEntityId))
            .Select(n => n.RelatedEntityId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var pending = new List<UserNotificationMessage>();
        foreach (var occurrence in due.Where(o => !alreadySent.Contains(o.Id)))
        {
            var recipients = await db.ClassEnrollments
                .Where(e => e.ClassId == occurrence.ClassId
                    && (e.Status == EnrollmentStatus.Active
                        || e.Status == EnrollmentStatus.PendingPayment
                        || e.Status == EnrollmentStatus.Suspended))
                .Select(e => e.StudentUserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            if (occurrence.Class?.TeacherUserId is { } teacherId && !recipients.Contains(teacherId))
                recipients.Add(teacherId);
            if (recipients.Count == 0)
                continue;

            var classTitle = occurrence.Class?.Title ?? "کلاس";
            var minutes = Math.Max(1, (int)Math.Ceiling((occurrence.StartsAtUtc - nowUtc).TotalMinutes));
            var body = $"{classTitle} تا {ToPersianDigits(minutes)} دقیقهٔ دیگر شروع می‌شود.";
            var payload = JsonSerializer.Serialize(new
            {
                classId = occurrence.ClassId,
                occurrenceId = occurrence.Id,
                startsAtUtc = occurrence.StartsAtUtc
            });

            var created = new List<int>();
            foreach (var userId in recipients)
            {
                try
                {
                    db.InAppNotifications.Add(InAppNotification.CreateInApp(
                        userId,
                        InAppNotification.TemplateSessionStartingSoon,
                        Title,
                        body,
                        InAppNotification.EntityClassSessionOccurrence,
                        occurrence.Id,
                        payload));
                    created.Add(userId);
                }
                catch (DomainException)
                {
                    // skip invalid row
                }
            }

            if (created.Count > 0)
                pending.Add(new UserNotificationMessage(
                    created, Title, body, "/dashboard", $"session-{occurrence.Id}",
                    RelatedEntityType: InAppNotification.EntityClassSessionOccurrence, RelatedEntityId: occurrence.Id,
                    PushMutedUserIds: await NotificationPreferences.PushMutedAsync(
                        db, created, InAppNotification.TemplateSessionStartingSoon, cancellationToken)));
        }

        if (pending.Count == 0)
            return;

        await db.SaveChangesAsync(cancellationToken);
        foreach (var message in pending)
            queue.Enqueue(message);
    }

    private static string ToPersianDigits(int value) =>
        string.Concat(value.ToString().Select(c => (char)('۰' + (c - '0'))));
}
