using System.Text.RegularExpressions;
using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>
/// Site colour palette. The frontend reads the active row and publishes it as CSS variables on every page
/// (public site and panel); nothing about the brand colours is locked in the stylesheet.
/// At most one theme is active (the rule lives in the theme command handlers).
/// </summary>
public class ThemeSetting : BaseEntity
{
    public const int NameMaxLength = 100;
    public const int ColorMaxLength = 7;

    private static readonly Regex HexColor =
        new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private ThemeSetting() { }

    public string Name { get; private set; } = string.Empty;

    // ----- brand and status -----
    public string PrimaryColor { get; private set; } = string.Empty;
    public string SecondaryColor { get; private set; } = string.Empty;
    public string HighlightColor { get; private set; } = string.Empty;
    public string NeutralColor { get; private set; } = string.Empty;
    public string SuccessColor { get; private set; } = string.Empty;
    public string ErrorColor { get; private set; } = string.Empty;
    public string WarningColor { get; private set; } = string.Empty;
    public string InfoColor { get; private set; } = string.Empty;

    // ----- surfaces and text -----
    public string SurfaceColor { get; private set; } = string.Empty;
    public string SurfaceMutedColor { get; private set; } = string.Empty;
    public string BorderColor { get; private set; } = string.Empty;
    public string TextColor { get; private set; } = string.Empty;
    public string TextMutedColor { get; private set; } = string.Empty;

    /// <summary>The palette the site was designed with (tobe.css); used for the seeded default theme.</summary>
    public static ThemePalette DefaultPalette { get; } = new(
        Primary: "#0e7a70",
        Secondary: "#0b2340",
        Highlight: "#3cc0af",
        Neutral: "#f4f6f6",
        Success: "#067647",
        Error: "#b42318",
        Warning: "#a04a05",
        Info: "#16395f",
        Surface: "#ffffff",
        SurfaceMuted: "#e8eeef",
        Border: "#dae2e4",
        Text: "#13202c",
        TextMuted: "#526372");

    public static bool IsValidHex(string? value) =>
        !string.IsNullOrWhiteSpace(value) && HexColor.IsMatch(value.Trim());

    public static ThemeSetting Create(string name, ThemePalette palette, int? currentUserId)
    {
        var theme = new ThemeSetting { Name = RequiredName(name) };
        theme.ApplyPalette(palette);
        theme.MarkCreated(currentUserId);
        return theme;
    }

    public void Update(string? name, ThemePalette palette, int currentUserId)
    {
        if (!string.IsNullOrWhiteSpace(name))
            Name = RequiredName(name);

        ApplyPalette(palette);
        MarkUpdated(currentUserId);
    }

    public ThemePalette ToPalette() => new(
        PrimaryColor, SecondaryColor, HighlightColor, NeutralColor,
        SuccessColor, ErrorColor, WarningColor, InfoColor,
        SurfaceColor, SurfaceMutedColor, BorderColor, TextColor, TextMutedColor);

    /// <summary>Only the colours that were sent change; every colour must be a six-digit hex.</summary>
    private void ApplyPalette(ThemePalette p)
    {
        PrimaryColor = Pick(PrimaryColor, p.Primary, "Primary color");
        SecondaryColor = Pick(SecondaryColor, p.Secondary, "Dark color");
        HighlightColor = Pick(HighlightColor, p.Highlight, "Accent color");
        NeutralColor = Pick(NeutralColor, p.Neutral, "Page background");
        SuccessColor = Pick(SuccessColor, p.Success, "Success color");
        ErrorColor = Pick(ErrorColor, p.Error, "Danger color");
        WarningColor = Pick(WarningColor, p.Warning, "Warning color");
        InfoColor = Pick(InfoColor, p.Info, "Info color");
        SurfaceColor = Pick(SurfaceColor, p.Surface, "Card background");
        SurfaceMutedColor = Pick(SurfaceMutedColor, p.SurfaceMuted, "Soft background");
        BorderColor = Pick(BorderColor, p.Border, "Border color");
        TextColor = Pick(TextColor, p.Text, "Text color");
        TextMutedColor = Pick(TextMutedColor, p.TextMuted, "Muted text color");
    }

    private static string Pick(string current, string? incoming, string label)
    {
        if (string.IsNullOrWhiteSpace(incoming))
        {
            if (string.IsNullOrEmpty(current))
                throw new DomainException($"{label} is required.");
            return current;
        }

        if (!IsValidHex(incoming))
            throw new DomainException($"{label} must be a six-digit code like #0e7a70.");

        return incoming.Trim().ToLowerInvariant();
    }

    private static string RequiredName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Theme name is required.");
        var trimmed = name.Trim();
        if (trimmed.Length > NameMaxLength)
            throw new DomainException($"Theme name can be at most {NameMaxLength} characters.");
        return trimmed;
    }
}

/// <summary>The colours of one theme (value object instead of a thirteen-argument list).</summary>
public sealed record ThemePalette(
    string? Primary,
    string? Secondary,
    string? Highlight,
    string? Neutral,
    string? Success,
    string? Error,
    string? Warning,
    string? Info,
    string? Surface,
    string? SurfaceMuted,
    string? Border,
    string? Text,
    string? TextMuted);
