using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Notifications;

/// <summary>Which switch on the notification settings page governs a template, read from its first segment.</summary>
public static class NotificationCategories
{
    private static readonly Dictionary<string, NotificationCategory> ByGroup = new()
    {
        ["class"] = NotificationCategory.Classes,
        ["session"] = NotificationCategory.Classes,
        ["attendance"] = NotificationCategory.Classes,
        ["assignment"] = NotificationCategory.Homework,
        ["quiz"] = NotificationCategory.Homework,
        ["certificate"] = NotificationCategory.Homework,
        ["invoice"] = NotificationCategory.Billing,
        ["payment"] = NotificationCategory.Billing,
        ["enrollment"] = NotificationCategory.Enrollment,
        ["waitlist"] = NotificationCategory.Enrollment,
        ["placement"] = NotificationCategory.Admin,
        ["contact"] = NotificationCategory.Admin,
        ["review"] = NotificationCategory.Admin,
        ["feedback"] = NotificationCategory.Admin,
        ["student"] = NotificationCategory.Admin,
        ["staff"] = NotificationCategory.Admin,
        ["backup"] = NotificationCategory.Admin
    };

    /// <summary>
    /// Null for what has no switch: "institute" is a message the director chose to send to these people,
    /// and an unknown group stays on so a new event can't go silent by accident.
    /// </summary>
    public static NotificationCategory? Of(string templateKey) =>
        ByGroup.TryGetValue(templateKey.Split('.')[0], out var category) ? category : null;

    /// <summary>Reception and management work only ever goes to these roles, so nobody else sees its switch.</summary>
    public static IReadOnlyList<NotificationCategory> ForRole(string role) =>
        Enum.GetValues<NotificationCategory>()
            .Where(c => c != NotificationCategory.Admin || RoleNames.AdminRoles.Contains(role))
            .ToList();
}

internal static class NotificationPreferences
{
    /// <summary>Those of <paramref name="userIds"/> who turned off device notifications for this template.</summary>
    public static async Task<IReadOnlyCollection<int>> PushMutedAsync(
        IUnitOfWork db,
        IReadOnlyCollection<int> userIds,
        string templateKey,
        CancellationToken cancellationToken)
    {
        if (NotificationCategories.Of(templateKey) is not { } category)
            return [];

        return await db.NotificationPreferences
            .Where(p => p.Category == category && !p.PushEnabled && userIds.Contains(p.UserId))
            .Select(p => p.UserId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Every category this role has a switch for; a category with no saved choice is on.</summary>
    public static async Task<List<NotificationPreferenceDto>> ForUserAsync(
        IUnitOfWork db,
        int userId,
        string role,
        CancellationToken cancellationToken)
    {
        var muted = await db.NotificationPreferences
            .Where(p => p.UserId == userId && !p.PushEnabled)
            .Select(p => p.Category)
            .ToListAsync(cancellationToken);

        return NotificationCategories.ForRole(role)
            .Select(c => new NotificationPreferenceDto(c.ToString(), !muted.Contains(c)))
            .ToList();
    }
}
