namespace LanguageInstitute.Application.Features.Assignments;

/// <summary>P039 ΓÇö server-side size/type limits for homework files. Not antivirus.</summary>
public static class SubmissionFileRules
{
    public const long MaxBytes = 10 * 1024 * 1024;

    public const string AllowedTypesHint = "PDF, Word, text, image, or audio";

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".txt", ".doc", ".docx", ".odt",
        ".jpg", ".jpeg", ".png", ".webp", ".gif",
        ".mp3", ".m4a", ".wav"
    };

    public static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "text/plain",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.oasis.opendocument.text",
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
        "audio/mpeg",
        "audio/mp4",
        "audio/x-m4a",
        "audio/wav",
        "audio/wave",
        "audio/x-wav"
    };

    public static string? Validate(string? fileName, string? contentType, long length)
    {
        if (length <= 0)
            return "File is empty.";
        if (length > MaxBytes)
            return $"File is too large. Maximum size is {MaxBytes / (1024 * 1024)} MB.";

        var ext = Path.GetExtension(fileName ?? "");
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            return $"File type is not allowed. Use {AllowedTypesHint}.";

        var mime = (contentType ?? "").Split(';')[0].Trim();
        if (string.IsNullOrWhiteSpace(mime))
            return $"File type is not allowed. Use {AllowedTypesHint}.";

        var mimeAllowed = AllowedMimeTypes.Contains(mime)
            || string.Equals(mime, "application/octet-stream", StringComparison.OrdinalIgnoreCase);
        if (!mimeAllowed)
            return $"File type is not allowed. Use {AllowedTypesHint}.";

        return null;
    }
}
