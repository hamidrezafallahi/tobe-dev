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

    // ----- typography -----
    /// <summary>Body font key from the fixed <see cref="ThemeFonts"/> list (or an uploaded font "custom-{id}").</summary>
    public string FontFamily { get; private set; } = ThemeFonts.Default;
    /// <summary>Heading font key; same rules as <see cref="FontFamily"/>.</summary>
    public string HeadingFontFamily { get; private set; } = ThemeFonts.Default;
    /// <summary>small / medium / large, or custom (then <see cref="BodyTextSizePx"/> is set).</summary>
    public string BodyTextSize { get; private set; } = ThemeTextSizes.Medium;
    public int? BodyTextSizePx { get; private set; }
    public string HeadingTextSize { get; private set; } = ThemeTextSizes.Medium;
    /// <summary>Size of the main heading (H1) in px; only when <see cref="HeadingTextSize"/> is custom.</summary>
    public int? HeadingTextSizePx { get; private set; }
    /// <summary>Weight of body text (100…1000 in steps of 100); null keeps the weights the site was designed with.</summary>
    public int? BodyFontWeight { get; private set; }
    /// <summary>Weight of headings (100…1000 in steps of 100); null keeps the designed weights.</summary>
    public int? HeadingFontWeight { get; private set; }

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

    /// <param name="isCustomFont">"custom-{id}" keys are accepted only when this returns true (an active uploaded font).</param>
    public static ThemeSetting Create(
        string name,
        ThemePalette palette,
        int? currentUserId,
        string? fontFamily = null,
        string? headingFontFamily = null,
        ThemeTypography? typography = null,
        Func<string, bool>? isCustomFont = null)
    {
        var theme = new ThemeSetting { Name = RequiredName(name) };
        theme.ApplyPalette(palette);
        theme.ApplyFonts(fontFamily, headingFontFamily, isCustomFont);
        theme.ApplyTypography(typography);
        theme.MarkCreated(currentUserId);
        return theme;
    }

    public void Update(
        string? name,
        ThemePalette palette,
        int currentUserId,
        string? fontFamily = null,
        string? headingFontFamily = null,
        ThemeTypography? typography = null,
        Func<string, bool>? isCustomFont = null)
    {
        if (!string.IsNullOrWhiteSpace(name))
            Name = RequiredName(name);

        ApplyPalette(palette);
        ApplyFonts(fontFamily, headingFontFamily, isCustomFont);
        ApplyTypography(typography);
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

    private void ApplyFonts(string? fontFamily, string? headingFontFamily, Func<string, bool>? isCustomFont)
    {
        FontFamily = PickFont(FontFamily, fontFamily, isCustomFont);
        HeadingFontFamily = PickFont(HeadingFontFamily, headingFontFamily, isCustomFont);
    }

    /// <summary>Empty means "unchanged"; only list keys or an active uploaded font are accepted.</summary>
    private static string PickFont(string current, string? incoming, Func<string, bool>? isCustomFont)
    {
        if (string.IsNullOrWhiteSpace(incoming))
            return string.IsNullOrWhiteSpace(current) ? ThemeFonts.Default : current;

        var key = incoming.Trim().ToLowerInvariant();
        var allowed = ThemeFonts.IsValid(key)
            || (CustomFont.IdFromKey(key) is not null && isCustomFont?.Invoke(key) == true);
        if (!allowed)
            throw new DomainException("The selected font is not in the allowed font list.");
        return key;
    }

    /// <summary>Null means "unchanged". A custom size needs a pixel value inside the allowed range.</summary>
    private void ApplyTypography(ThemeTypography? t)
    {
        if (t is null) return;

        (BodyTextSize, BodyTextSizePx) = PickSize(
            BodyTextSize, BodyTextSizePx, t.BodySize, t.BodySizePx,
            ThemeTextSizes.MinBodyPx, ThemeTextSizes.MaxBodyPx, "Body text");
        (HeadingTextSize, HeadingTextSizePx) = PickSize(
            HeadingTextSize, HeadingTextSizePx, t.HeadingSize, t.HeadingSizePx,
            ThemeTextSizes.MinHeadingPx, ThemeTextSizes.MaxHeadingPx, "Heading");
        BodyFontWeight = PickWeight(BodyFontWeight, t.BodyWeight, "Body text");
        HeadingFontWeight = PickWeight(HeadingFontWeight, t.HeadingWeight, "Heading");
    }

    /// <summary>Null means "unchanged", 0 means "as designed" (cleared); otherwise one of the ten weight levels.</summary>
    private static int? PickWeight(int? current, int? incoming, string label)
    {
        if (incoming is null) return current;
        if (incoming == 0) return null;
        if (!ThemeFontWeights.IsValid(incoming.Value))
            throw new DomainException($"{label} weight must be between {ThemeFontWeights.Min} and {ThemeFontWeights.Max} in steps of {ThemeFontWeights.Step}.");
        return incoming;
    }

    private static (string Size, int? Px) PickSize(
        string currentSize, int? currentPx, string? size, int? px, int min, int max, string label)
    {
        var key = string.IsNullOrWhiteSpace(size) ? currentSize : size.Trim().ToLowerInvariant();
        if (!ThemeTextSizes.IsValid(key))
            throw new DomainException($"{label} size must be small, medium, large or custom.");

        if (key != ThemeTextSizes.Custom)
            return (key, null);

        var value = px ?? currentPx;
        if (value is null || value < min || value > max)
            throw new DomainException($"{label} custom size must be between {min} and {max} px.");
        return (key, value);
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

/// <summary>
/// Fixed list of fonts the admin can pick. Must stay identical to FrontEnd/lib/fontCatalog.ts: an unknown key is
/// never stored, so no free-form value can reach the site's CSS.
/// </summary>
public static class ThemeFonts
{
    public const string Default = "vazirmatn";
    public const int MaxLength = 40;

    public static readonly IReadOnlyCollection<string> Keys = new HashSet<string>(StringComparer.Ordinal)
    {
        // general
        "vazirmatn", "noto-sans-arabic", "harmattan", "mada", "tajawal", "cairo", "readex-pro",
        // formal
        "noto-naskh-arabic", "amiri", "scheherazade-new", "lateef", "markazi-text",
        // fancy
        "lalezar", "reem-kufi", "el-messiri", "changa", "aref-ruqaa", "rakkas", "lemonada", "noto-nastaliq-urdu",
    };

    public static bool IsValid(string? key) => key is not null && Keys.Contains(key);
}

/// <summary>Text sizes: three presets or a custom pixel size. The frontend turns them into --text-scale / --heading-scale.</summary>
public static class ThemeTextSizes
{
    public const string Small = "small";
    public const string Medium = "medium";
    public const string Large = "large";
    public const string Custom = "custom";
    public const int MaxLength = 10;

    public const int MinBodyPx = 12;
    public const int MaxBodyPx = 24;
    public const int MinHeadingPx = 20;
    public const int MaxHeadingPx = 80;

    public static bool IsValid(string? key) => key is Small or Medium or Large or Custom;
}

/// <summary>Text-size settings of a theme; a null member means "unchanged".</summary>
public sealed record ThemeTypography(
    string? BodySize,
    int? BodySizePx,
    string? HeadingSize,
    int? HeadingSizePx,
    int? BodyWeight = null,
    int? HeadingWeight = null);

/// <summary>Ten font-weight levels the admin can pick for body text and headings (CSS font-weight 100…1000).</summary>
public static class ThemeFontWeights
{
    public const int Min = 100;
    public const int Max = 1000;
    public const int Step = 100;

    public static bool IsValid(int value) => value is >= Min and <= Max && value % Step == 0;
}
