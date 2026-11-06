namespace LanguageInstitute.Application.Features.SiteContent;

/// <summary>
/// Limits for images shown on the public site (announcement bar backgrounds). Raster formats only, checked by
/// content signature as well as extension, so an SVG or HTML file can never be served from uploads/site.
/// </summary>
public static class SiteImageRules
{
    public const long MaxBytes = 2 * 1024 * 1024;

    public const string AllowedTypesHint = "JPG, PNG, WebP or GIF";

    private static readonly Dictionary<string, string> ExtensionByFormat = new()
    {
        ["jpeg"] = ".jpg",
        ["png"] = ".png",
        ["gif"] = ".gif",
        ["webp"] = ".webp",
    };

    /// <summary>Returns an error message, or null when the image is acceptable.</summary>
    public static string? Validate(string? fileName, long length)
    {
        if (length <= 0)
            return "The image file is empty.";
        if (length > MaxBytes)
            return $"The image can be at most {MaxBytes / (1024 * 1024)} MB.";

        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".gif" or ".webp"))
            return $"Only {AllowedTypesHint} images are accepted.";

        return null;
    }

    /// <summary>The extension to store the file with, decided from its first bytes; null when it is not a supported image.</summary>
    public static string? ExtensionFromSignature(ReadOnlySpan<byte> head)
    {
        var format = DetectFormat(head);
        return format is null ? null : ExtensionByFormat[format];
    }

    private static string? DetectFormat(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF)
            return "jpeg";
        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "png";
        if (h.Length >= 6 && h[0] == 'G' && h[1] == 'I' && h[2] == 'F' && h[3] == '8' && (h[4] == '7' || h[4] == '9') && h[5] == 'a')
            return "gif";
        if (h.Length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' && h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P')
            return "webp";
        return null;
    }
}
