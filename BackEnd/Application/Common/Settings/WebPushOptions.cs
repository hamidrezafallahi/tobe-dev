namespace LanguageInstitute.Application.Common.Settings;

/// <summary>
/// Native notifications through the standard Web Push protocol (no Firebase project). Off until the VAPID pair is
/// set: WebPush__Enabled=true, WebPush__Subject, WebPush__PublicKey, WebPush__PrivateKey. Changing the pair drops
/// every existing subscription, so generate it once per environment.
/// </summary>
public class WebPushOptions
{
    public const string SectionName = "WebPush";

    public bool Enabled { get; set; }
    /// <summary>Contact the push services can reach: "mailto:..." or an https URL.</summary>
    public string? Subject { get; set; }
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
    /// <summary>How long a push service keeps a message for a phone that is offline.</summary>
    public int TimeToLiveSeconds { get; set; } = 86400;
    public int MaxConcurrentSends { get; set; } = 8;
    /// <summary>Minutes before a class starts that its students and teacher are reminded. 0 turns the reminder off.</summary>
    public int ClassReminderMinutes { get; set; } = 15;

    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(Subject)
        && !string.IsNullOrWhiteSpace(PublicKey)
        && !string.IsNullOrWhiteSpace(PrivateKey);
}
