namespace LanguageInstitute.Application.Features.SiteContent;

/// <summary>Rules for fonts uploaded in the theme studio: woff2 / woff / ttf / otf, at most 5 MB.</summary>
public static class SiteFontRules
{
    public const long MaxBytes = 5L * 1024 * 1024;

    public const string AllowedTypesHint = "woff2, woff, ttf or otf";

    /// <summary>Returns an error message, or null when the file name and size are acceptable.</summary>
    public static string? Validate(string? fileName, long length)
    {
        if (length <= 0)
            return "The font file is empty.";
        if (length > MaxBytes)
            return $"The font can be at most {MaxBytes / (1024 * 1024)} MB.";
        return ExtensionOf(fileName) is null ? $"Only {AllowedTypesHint} fonts are accepted." : null;
    }

    /// <summary>The lower-case extension without the dot, or null when it is not an accepted font type.</summary>
    public static string? ExtensionOf(string? fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();
        return ext is "woff2" or "woff" or "ttf" or "otf" ? ext : null;
    }

    /// <summary>True when the first four bytes are the signature of the given font type.</summary>
    public static bool SignatureMatches(string ext, ReadOnlySpan<byte> h)
    {
        if (h.Length < 4)
            return false;
        return ext switch
        {
            "woff2" => h[0] == (byte)'w' && h[1] == (byte)'O' && h[2] == (byte)'F' && h[3] == (byte)'2',
            "woff" => h[0] == (byte)'w' && h[1] == (byte)'O' && h[2] == (byte)'F' && h[3] == (byte)'F',
            "otf" => h[0] == (byte)'O' && h[1] == (byte)'T' && h[2] == (byte)'T' && h[3] == (byte)'O',
            "ttf" => (h[0] == 0x00 && h[1] == 0x01 && h[2] == 0x00 && h[3] == 0x00)
                     || (h[0] == (byte)'t' && h[1] == (byte)'r' && h[2] == (byte)'u' && h[3] == (byte)'e'),
            _ => false,
        };
    }
}
