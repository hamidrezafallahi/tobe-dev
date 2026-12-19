using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Persisted provider selection and encrypted configuration. Secrets are never exposed by DTOs.
/// </summary>
public class PaymentProviderSetting : BaseEntity
{
    public const int ProviderKeyMaxLength = 40;
    public const int StatusMaxLength = 200;

    private PaymentProviderSetting() { }

    public string ProviderKey { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; }
    public string? EncryptedSettings { get; private set; }
    public DateTime? ConfiguredAt { get; private set; }
    public DateTime? LastCheckedAt { get; private set; }
    public string LastCheckStatus { get; private set; } = "NotChecked";
    public string? LastCheckMessage { get; private set; }

    public static PaymentProviderSetting Register(
        string providerKey,
        string displayName,
        bool enabled = false,
        int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(providerKey) || providerKey.Trim().Length > ProviderKeyMaxLength)
            throw new DomainException("Payment provider key is invalid.");
        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("Payment provider display name is required.");
        var setting = new PaymentProviderSetting
        {
            ProviderKey = providerKey.Trim().ToLowerInvariant(),
            DisplayName = displayName.Trim(),
            IsEnabled = enabled
        };
        setting.MarkCreated(currentUserId);
        setting.SetActive(false, currentUserId);
        return setting;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(EncryptedSettings) && ConfiguredAt.HasValue;

    public void Configure(string encryptedSettings, bool enabled, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(encryptedSettings))
            throw new DomainException("Provider settings are required.");
        EncryptedSettings = encryptedSettings;
        ConfiguredAt = DateTime.UtcNow;
        IsEnabled = enabled;
        MarkUpdated(currentUserId);
    }

    public void SetEnabled(bool enabled, int? currentUserId = null)
    {
        IsEnabled = enabled;
        if (!enabled) SetActive(false, currentUserId);
        else MarkUpdated(currentUserId);
    }

    public void Activate(bool active, int? currentUserId = null)
    {
        if (active && (!IsEnabled || !IsConfigured))
            throw new DomainException("An unconfigured or disabled provider cannot be active.");
        SetActive(active, currentUserId);
    }

    public void RecordCheck(string status, string? message, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(status) || status.Length > StatusMaxLength)
            throw new DomainException("Provider check status is invalid.");
        LastCheckedAt = DateTime.UtcNow;
        LastCheckStatus = status.Trim();
        LastCheckMessage = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        MarkUpdated(currentUserId);
    }
}
