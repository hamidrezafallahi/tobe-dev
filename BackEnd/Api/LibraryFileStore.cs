using LanguageInstitute.Domain.Enums;

namespace Api;

/// <summary>Saves uploaded library files under wwwroot/uploads/library and guesses their media type.</summary>
public static class LibraryFileStore
{
    /// <summary>Matches nginx client_max_body_size (100M); Kestrel's own default (30 MB) rejected class videos.</summary>
    public const long MaxUploadBytes = 100L * 1024 * 1024;

    private static readonly string[] AudioExtensions =
        [".mp3", ".wav", ".m4a", ".ogg", ".oga", ".opus", ".aac", ".flac", ".wma", ".amr", ".weba"];

    private static readonly string[] VideoExtensions =
        [".mp4", ".m4v", ".webm", ".mov", ".mkv", ".avi", ".wmv", ".3gp", ".mpeg", ".mpg", ".ogv", ".flv"];

    /// <summary>Folder uploaded library files go to (under wwwroot/uploads).</summary>
    public static string UploadsRoot(IWebHostEnvironment env) => Path.Combine(
        env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"),
        "uploads",
        "library");

    /// <summary>Message returned when the disk refuses the file (e.g. a root-owned volume for the app user).</summary>
    public const string SaveFailedError = "The server could not save the file. Check that the uploads folder is writable.";

    /// <summary>
    /// Startup check: in production the API runs as the non-root "app" user, so a mounted uploads
    /// folder owned by root makes every upload fail. Say so loudly instead of failing per request.
    /// </summary>
    public static void CheckWritable(IWebHostEnvironment env, ILogger logger)
    {
        var root = UploadsRoot(env);
        try
        {
            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Uploads folder {UploadsRoot} is not writable; file uploads will fail", root);
        }
    }

    public static async Task<string> SaveAsync(IWebHostEnvironment env, IFormFile file, CancellationToken ct)
    {
        var uploadsRoot = UploadsRoot(env);
        Directory.CreateDirectory(uploadsRoot);

        var originalName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(originalName))
            originalName = "upload.bin";

        foreach (var c in Path.GetInvalidFileNameChars())
            originalName = originalName.Replace(c, '_');

        var storedName = $"{Guid.NewGuid():N}_{originalName}";
        var fullPath = Path.Combine(uploadsRoot, storedName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream, ct);

        return $"/uploads/library/{storedName}";
    }

    /// <summary>
    /// wwwroot-relative segments of a stored FilePath ("/uploads/library/a b.mp3", or a full http(s) URL to it);
    /// null when it would leave wwwroot. Only http(s) URLs are parsed: on Linux "/uploads/..." also parses as a
    /// file:// URI whose AbsolutePath escapes spaces and Persian letters (%20), so such files were never found.
    /// </summary>
    public static string[]? RelativeSegments(string filePath)
    {
        var relativePath = filePath;
        if (Uri.TryCreate(filePath, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            relativePath = Uri.UnescapeDataString(uri.AbsolutePath);
        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(segment => segment is "." or "..") ? null : segments;
    }

    /// <summary>Best-effort removal of a file saved by <see cref="SaveAsync"/> whose upload was then refused.</summary>
    public static void TryDelete(IWebHostEnvironment env, string filePath)
    {
        try
        {
            var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
            var fullPath = Path.GetFullPath(Path.Combine(webRoot, filePath.TrimStart('/', '\\')));
            if (fullPath.StartsWith(Path.GetFullPath(webRoot), StringComparison.OrdinalIgnoreCase))
                File.Delete(fullPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static bool TryResolveMediaType(
        string? rawMediaType,
        string? fileName,
        string? mimeType,
        out MediaType mediaType)
    {
        if (!string.IsNullOrWhiteSpace(rawMediaType))
        {
            var normalized = rawMediaType.Trim();
            if (normalized.Equals("other", StringComparison.OrdinalIgnoreCase))
            {
                mediaType = MediaType.Document;
                return true;
            }

            if (Enum.TryParse<MediaType>(normalized, ignoreCase: true, out mediaType))
                return true;
        }

        var mime = (mimeType ?? "").ToLowerInvariant();
        var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (mime.Contains("pdf") || extension == ".pdf")
        {
            mediaType = MediaType.Pdf;
            return true;
        }
        if (mime.StartsWith("audio/") || AudioExtensions.Contains(extension))
        {
            mediaType = MediaType.Audio;
            return true;
        }
        if (mime.StartsWith("video/") || VideoExtensions.Contains(extension))
        {
            mediaType = MediaType.Video;
            return true;
        }

        mediaType = MediaType.Document;
        return true;
    }
}
