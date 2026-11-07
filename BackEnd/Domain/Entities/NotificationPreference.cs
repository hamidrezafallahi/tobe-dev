using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

/// <summary>A user's choice for one category of device notifications. No row means the category is on.</summary>
public class NotificationPreference : BaseEntity
{
    private NotificationPreference() { }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public NotificationCategory Category { get; private set; }
    public bool PushEnabled { get; private set; }

    public static NotificationPreference Create(int userId, NotificationCategory category, bool pushEnabled)
    {
        if (userId <= 0)
            throw new DomainException("User is required.");

        var preference = new NotificationPreference
        {
            UserId = userId,
            Category = category,
            PushEnabled = pushEnabled
        };
        preference.MarkCreated(userId);
        return preference;
    }

    public void SetPushEnabled(bool enabled)
    {
        PushEnabled = enabled;
        MarkUpdated(UserId);
    }
}
