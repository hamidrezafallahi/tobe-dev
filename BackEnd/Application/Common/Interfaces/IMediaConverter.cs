namespace LanguageInstitute.Application.Common.Interfaces;

/// <summary>
/// Makes audio/video play in every browser: an iPhone video (HEVC), an Android voice note (AMR/3GP),
/// WhatsApp audio (Opus), WMA/WMV/AVI/MKV/FLV… do not play everywhere, so they get a converted copy.
/// </summary>
public interface IMediaConverter
{
    /// <summary>
    /// Writes a copy next to <paramref name="inputPath"/> when the original would not play everywhere.
    /// A result with <see cref="MediaConversionResult.OutputPath"/> null means the original is fine as it is.
    /// </summary>
    Task<MediaConversionResult> MakePlayableAsync(string inputPath, bool video, CancellationToken cancellationToken = default);
}

/// <param name="ToolMissing">ffmpeg/ffprobe is not installed: nothing was decided, try again later.</param>
public sealed record MediaConversionResult(bool Ok, string? OutputPath, string? MimeType, string? Error, bool ToolMissing = false)
{
    public static MediaConversionResult AsIs() => new(true, null, null, null);
    public static MediaConversionResult Converted(string path, string mimeType) => new(true, path, mimeType, null);
    public static MediaConversionResult Fail(string error) => new(false, null, null, error);
    public static MediaConversionResult Missing(string error) => new(false, null, null, error, ToolMissing: true);
}
