namespace LanguageInstitute.Application.Common.Settings;

/// <summary>SMS notifications (Kavenegar). Disabled by default; set Sms__Enabled=true and Sms__ApiKey in .env.</summary>
public class SmsOptions
{
    public const string SectionName = "Sms";

    public bool Enabled { get; set; }
    /// <summary>Only "Kavenegar" is supported.</summary>
    public string Provider { get; set; } = "Kavenegar";
    public string? ApiKey { get; set; }
    /// <summary>Sender line number. Empty = Kavenegar account default line.</summary>
    public string? Sender { get; set; }
    public string BaseUrl { get; set; } = "https://api.kavenegar.com/v1";
    public int TimeoutSeconds { get; set; } = 10;
    /// <summary>Staff mobiles that receive a text for every new public placement request.</summary>
    public string[] PlacementNotifyNumbers { get; set; } = [];
}
