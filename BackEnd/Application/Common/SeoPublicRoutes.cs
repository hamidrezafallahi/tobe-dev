using System.Text.RegularExpressions;

namespace LanguageInstitute.Application.Common;

public static partial class SeoPublicRoutes
{
    public static string? Normalize(string? path)
    {
        if (path is null || path.Length > 1500) return null;
        var decoded = Uri.UnescapeDataString(path);
        return decoded.Length <= 500 && !decoded.Any(char.IsControl) &&
            !decoded.Contains("/.", StringComparison.Ordinal) && PublicPath().IsMatch(decoded) ? decoded : null;
    }

    public static bool IsPublicPath(string? path) => Normalize(path) is not null;
    [GeneratedRegex(@"^/(?:courses(?:/[1-9][0-9]*)?|teachers(?:/[1-9][0-9]*)?|articles(?:/[\p{L}\p{N}_.~-]+)?|grammar(?:/[\p{L}\p{N}_.~-]+)?|vocabulary|schedule|placement-request|about|faq|contact|library|developers/mcp)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PublicPath();
}
