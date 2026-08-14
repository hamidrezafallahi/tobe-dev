namespace LanguageInstitute.Application.Common.Settings;

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public bool Enabled { get; set; }
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseSsl { get; set; }
    public string FromAddress { get; set; } = "noreply@institute.local";
    public string FromName { get; set; } = "Language Institute";
    public string? SiteUrl { get; set; }
}
