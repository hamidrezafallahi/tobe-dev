namespace LanguageInstitute.Domain.Entities;

/// <summary>Public metadata overrides only. Authorization and publication stay in their existing domains.</summary>
public sealed class SeoSetting
{
    public int Id { get; set; }
    public string RoutePath { get; set; } = "/";
    public bool MatchPrefix { get; set; }
    public string? TitleFa { get; set; }
    public string? TitleEn { get; set; }
    public string? DescriptionFa { get; set; }
    public string? DescriptionEn { get; set; }
    public string? CanonicalPath { get; set; }
    public string? OgImageUrl { get; set; }
    public bool RobotsIndex { get; set; } = true;
    public bool RobotsFollow { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
