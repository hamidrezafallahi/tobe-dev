namespace LanguageInstitute.Application.Common.Settings;

/// <summary>P093 — API rate-limit switch. Surfaced by P095 GET /api/Features (config is source of truth).</summary>
public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>When false, auth/upload policies are not registered. Chat still uses P077.</summary>
    public bool Enabled { get; set; } = true;
}
