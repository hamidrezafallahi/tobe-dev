using System.Text.RegularExpressions;

namespace LanguageInstitute.Application.Common.IndexNow;

/// <summary>Canonical public URL rules for TOBE IndexNow. Cookie locale URLs are not expanded.</summary>
public static class IndexNowUrlPolicy
{
    private static readonly Regex KeyPattern = new("^[A-Za-z0-9-]{8,128}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly string[] PrivatePrefixes =
    [
        "/api", "/auth", "/mcp", "/health", "/dashboard", "/account", "/login", "/register",
        "/classroom", "/classroom-tools-preview", "/join", "/verify"
    ];

    private static readonly string[] PublicExact =
    [
        "/", "/courses", "/schedule", "/placement-request", "/grammar", "/vocabulary",
        "/articles", "/teachers", "/about", "/faq", "/contact", "/library", "/developers/mcp"
    ];

    public static bool IsValidKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && KeyPattern.IsMatch(key.Trim());

    public static bool TryCreateSiteUri(string? siteUrl, out Uri site)
    {
        site = null!;
        if (!Uri.TryCreate(siteUrl?.Trim(), UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttps)
            return false;
        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;
        if (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return false;
        site = uri;
        return true;
    }

    public static IReadOnlyList<string> ExpandPublicUrls(string siteUrl, IEnumerable<string> relativePaths)
    {
        if (!TryCreateSiteUri(siteUrl, out _))
            return [];

        var urls = new List<string>();
        foreach (var raw in relativePaths)
        {
            if (TryNormalizePublicUrl(siteUrl, raw, out var normalized) &&
                !urls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                urls.Add(normalized);
        }

        return urls;
    }

    public static bool TryNormalizePublicUrl(string siteUrl, string? url, out string normalized)
    {
        normalized = string.Empty;
        if (!TryCreateSiteUri(siteUrl, out var site) || string.IsNullOrWhiteSpace(url))
            return false;

        var input = url.Trim();
        // Root-relative paths can otherwise be parsed as absolute file URIs on Unix.
        if (input.StartsWith("//", StringComparison.Ordinal) || input.Contains('\\'))
            return false;
        Uri? uri;
        if (input.StartsWith('/'))
        {
            if (!Uri.TryCreate(site, input, out uri)) return false;
        }
        else if (!Uri.TryCreate(input, UriKind.Absolute, out uri))
        {
            if (!Uri.TryCreate(site, "/" + input, out uri)) return false;
        }

        if (!string.Equals(uri.Host, site.Host, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttps)
            return false;

        var path = uri.AbsolutePath.TrimEnd('/');
        if (string.IsNullOrEmpty(path))
            path = "/";
        if (IsPrivatePath(path) || !IsPublicPath(path))
            return false;

        normalized = path == "/"
            ? $"{site.Scheme}://{site.Authority}"
            : $"{site.Scheme}://{site.Authority}{path}";
        return true;
    }

    public static bool IsTrustedEndpoint(string? endpoint)
    {
        if (!Uri.TryCreate(endpoint?.Trim(), UriKind.Absolute, out var uri))
            return false;
        return uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Query)
            && (uri.Host.Equals("api.indexnow.org", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("www.bing.com", StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsRetryableStatus(int statusCode) =>
        statusCode == 408 || statusCode == 429 || statusCode >= 500;

    public static bool IsAcceptedStatus(int statusCode) =>
        statusCode is 200 or 202;

    private static bool IsPublicPath(string path)
    {
        if (PublicExact.Contains(path, StringComparer.OrdinalIgnoreCase))
            return true;
        return path.StartsWith("/courses/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/grammar/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/articles/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/teachers/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPrivatePath(string path)
    {
        foreach (var prefix in PrivatePrefixes)
        {
            if (path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
