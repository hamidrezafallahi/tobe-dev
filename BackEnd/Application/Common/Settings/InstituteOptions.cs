namespace LanguageInstitute.Application.Common.Settings;

/// <summary>Brand / display name for the institute (PDFs, email FromName fallback).</summary>
public class InstituteOptions
{
    public const string SectionName = "Institute";

    /// <summary>Public display name, e.g. کالج زبان tobe.</summary>
    public string DisplayName { get; set; } = "کالج زبان tobe";
}
