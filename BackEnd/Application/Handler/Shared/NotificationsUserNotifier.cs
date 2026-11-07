using System.Globalization;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>One notification, saved for each recipient and sent to their open pages and devices.</summary>
public sealed record NotificationDraft(
    string TemplateKey,
    string Title,
    string Body,
    string RelatedEntityType,
    int RelatedEntityId,
    string Url,
    /// <summary>Device notifications with the same tag replace each other; default is one per template and entity.</summary>
    string? Tag = null,
    /// <summary>Stays on screen until dismissed. Only for what the user must act on now.</summary>
    bool Urgent = false,
    /// <summary>Label of a button on the device notification, e.g. "ورود به کلاس".</summary>
    string? ActionLabel = null,
    /// <summary>Tells again someone already told about this template and entity (a changed grade, say): their row is updated and unread again.</summary>
    bool Repeat = false);

/// <summary>
/// The way business events notify people. Runs after the event itself is saved and never throws, so a failed
/// notification can't undo or fail a payment, an enrollment or a grade. The texts are in NotificationsEvents.cs.
/// </summary>
public sealed partial class UserNotifier(IUnitOfWork db, INotificationQueue queue, ILogger<UserNotifier> logger)
{
    public Task SendAsync(IEnumerable<int> userIds, NotificationDraft draft) =>
        Guard(() => SendCoreAsync(userIds, draft));

    private async Task SendCoreAsync(IEnumerable<int> userIds, NotificationDraft draft)
    {
        var recipients = userIds.Where(id => id > 0).Distinct().ToList();
        if (recipients.Count == 0)
            return;

        var title = NotificationText.Fit(draft.Title, InAppNotification.TitleMaxLength);
        var body = NotificationText.Fit(draft.Body, InAppNotification.BodyMaxLength);
        var payload = JsonSerializer.Serialize(new { url = draft.Url });

        // The table holds one row per user, template and entity.
        var existing = await db.InAppNotifications
            .Where(n => n.TemplateKey == draft.TemplateKey
                && n.RelatedEntityType == draft.RelatedEntityType
                && n.RelatedEntityId == draft.RelatedEntityId
                && recipients.Contains(n.UserId))
            .ToListAsync(CancellationToken.None);
        if (draft.Repeat)
        {
            foreach (var row in existing)
                row.Resend(title, body, payload);
        }
        else
        {
            recipients = recipients.Except(existing.Select(n => n.UserId)).ToList();
            if (recipients.Count == 0)
                return;
        }

        // The bell always gets its row; a choice only silences the device. What can't wait is never silenced.
        var pushMuted = draft.Urgent
            ? []
            : await NotificationPreferences.PushMutedAsync(db, recipients, draft.TemplateKey, CancellationToken.None);

        var known = existing.Select(n => n.UserId).ToHashSet();
        var added = recipients
            .Where(userId => !known.Contains(userId))
            .Select(userId => InAppNotification.CreateInApp(
                userId, draft.TemplateKey, title, body, draft.RelatedEntityType, draft.RelatedEntityId, payload))
            .ToList();
        foreach (var row in added)
            db.InAppNotifications.Add(row);

        try
        {
            // The event is already saved: a request cancelled now must not lose the news about it.
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            // Left in the context, these rows would fail every later save of the request that caused this event.
            foreach (var row in added)
                db.InAppNotifications.Remove(row);
            throw;
        }

        queue.Enqueue(new UserNotificationMessage(
            recipients,
            title,
            body,
            draft.Url,
            draft.Tag ?? $"{draft.TemplateKey}-{draft.RelatedEntityId}",
            draft.Urgent,
            draft.ActionLabel,
            draft.RelatedEntityType,
            draft.RelatedEntityId,
            pushMuted));
    }

    private async Task Guard(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "A notification could not be created.");
        }
    }

    public Task<List<int>> UsersInRoleAsync(string role) =>
        db.Users.Where(u => u.Role.Name == role).Select(u => u.Id).ToListAsync(CancellationToken.None);

    /// <summary>The reception desk: staff accounts, or the director where the institute has none yet.</summary>
    public async Task<List<int>> ReceptionAsync()
    {
        var staff = await UsersInRoleAsync(RoleNames.Staff);
        return staff.Count > 0 ? staff : await UsersInRoleAsync(RoleNames.Director);
    }

    public Task<List<int>> ClassStudentsAsync(int classId, bool activeOnly = false)
    {
        var enrollments = NotificationFanOut.ReachableEnrollments(db).Where(e => e.ClassId == classId);
        if (activeOnly)
            enrollments = enrollments.Where(e => e.Status == EnrollmentStatus.Active);
        return enrollments.Select(e => e.StudentUserId).Distinct().ToListAsync(CancellationToken.None);
    }
}

/// <summary>How amounts and dates read in a notification: Persian digits, Jalali calendar, Tehran time.</summary>
public static class NotificationText
{
    /// <summary>Iran has kept UTC+3:30 all year since 2022; a fixed offset needs no time zone data on the server.</summary>
    public static readonly TimeSpan TehranOffset = TimeSpan.FromHours(3.5);

    private static readonly string[] JalaliMonths =
    [
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
    ];

    public static DateTime ToTehran(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + TehranOffset;

    public static string Digits(string value) =>
        string.Concat(value.Select(c => c is >= '0' and <= '9' ? (char)('۰' + (c - '0')) : c));

    public static string Number(decimal value) =>
        Digits(value.ToString("#,0", CultureInfo.InvariantCulture)).Replace(',', '٬');

    public static string Money(decimal amount, string? currency) => $"{Number(amount)} {currency switch
    {
        null or "" or "IRR" => "ریال",
        "IRT" => "تومان",
        _ => currency
    }}";

    public static string Date(DateTime local)
    {
        var calendar = new PersianCalendar();
        return $"{Digits(calendar.GetDayOfMonth(local).ToString(CultureInfo.InvariantCulture))} {JalaliMonths[calendar.GetMonth(local) - 1]}";
    }

    public static string Date(DateOnly date) => Date(date.ToDateTime(TimeOnly.MinValue));

    public static string When(DateTime utc)
    {
        var local = ToTehran(utc);
        return $"{Date(local)} ساعت {Digits(local.ToString("HH:mm", CultureInfo.InvariantCulture))}";
    }

    public static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    public static string Fit(string text, int max)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= max ? trimmed : $"{trimmed[..(max - 3)]}...";
    }
}
