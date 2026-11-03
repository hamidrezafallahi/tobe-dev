using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>What ffprobe reports about a file (only what the playability rules need).</summary>
public sealed record MediaProbe(string FormatName, IReadOnlyList<MediaProbeStream> Streams)
{
    public MediaProbeStream? FirstVideo => Streams.FirstOrDefault(s => s.CodecType == "video" && !s.IsCoverArt);
    public MediaProbeStream? FirstAudio => Streams.FirstOrDefault(s => s.CodecType == "audio");
}

public sealed record MediaProbeStream(string CodecType, string CodecName, string? PixelFormat, string? Profile, bool IsCoverArt);

/// <summary>Copy = keep the stream as it is (it plays everywhere); Encode = re-encode it.</summary>
public enum StreamAction { None, Copy, Encode }

public sealed record PlaybackPlan(bool KeepOriginal, StreamAction Video, StreamAction Audio)
{
    public static readonly PlaybackPlan Original = new(true, StreamAction.None, StreamAction.None);
}

/// <summary>
/// Which files play in every current browser (Chrome, Edge, Firefox, Safari on iPhone and Mac, Android):
/// video = H.264 (8-bit 4:2:0) with AAC or MP3 sound in an .mp4/.m4v file; audio = .mp3, AAC in .m4a/.mp4, or PCM .wav.
/// Everything else gets a copy: only what is not playable is re-encoded, the rest is copied as it is.
/// </summary>
public static class WebPlayableMedia
{
    private static readonly string[] Mp4Extensions = [".mp4", ".m4v"];
    private static readonly string[] SafeAudioInVideo = ["aac", "mp3"];

    public static PlaybackPlan Plan(MediaProbe probe, string extension, bool video)
    {
        var ext = extension.ToLowerInvariant();
        var mp4Family = probe.FormatName.Contains("mp4", StringComparison.OrdinalIgnoreCase)
                        || probe.FormatName.Contains("mov", StringComparison.OrdinalIgnoreCase);
        var a = probe.FirstAudio;
        var v = probe.FirstVideo;

        if (!video || v is null)
        {
            if (a is null)
                return new PlaybackPlan(false, StreamAction.None, StreamAction.None);
            var playsAsIs = (ext == ".mp3" && a.CodecName == "mp3")
                            || (ext is ".m4a" or ".mp4" && mp4Family && a.CodecName == "aac")
                            || (ext == ".wav" && a.CodecName is "pcm_s16le" or "pcm_u8");
            // A video file holding only sound becomes an audio-only MP4 (still plays in a <video>).
            if (video && !playsAsIs)
                return new PlaybackPlan(false, StreamAction.None, SafeAudioInVideo.Contains(a.CodecName) ? StreamAction.Copy : StreamAction.Encode);
            return playsAsIs ? PlaybackPlan.Original : new PlaybackPlan(false, StreamAction.None, StreamAction.Encode);
        }

        var profile = v.Profile ?? string.Empty;
        var videoOk = v.CodecName == "h264"
                      && v.PixelFormat is "yuv420p" or "yuvj420p"
                      && !profile.Contains("10")
                      && !profile.Contains("4:2:2")
                      && !profile.Contains("4:4:4");
        var audioOk = a is null || SafeAudioInVideo.Contains(a.CodecName);
        if (videoOk && audioOk && mp4Family && Mp4Extensions.Contains(ext))
            return PlaybackPlan.Original;
        return new PlaybackPlan(
            false,
            videoOk ? StreamAction.Copy : StreamAction.Encode,
            a is null ? StreamAction.None : audioOk ? StreamAction.Copy : StreamAction.Encode);
    }

    public static MediaProbe ParseProbe(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var format = root.TryGetProperty("format", out var f) && f.TryGetProperty("format_name", out var fn)
            ? fn.GetString() ?? string.Empty
            : string.Empty;
        var streams = new List<MediaProbeStream>();
        if (root.TryGetProperty("streams", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in list.EnumerateArray())
            {
                string? Str(string name) => s.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
                var coverArt = s.TryGetProperty("disposition", out var d)
                               && d.TryGetProperty("attached_pic", out var pic)
                               && pic.ValueKind == JsonValueKind.Number && pic.GetInt32() == 1;
                streams.Add(new MediaProbeStream(Str("codec_type") ?? "", Str("codec_name") ?? "", Str("pix_fmt"), Str("profile"), coverArt));
            }
        }
        return new MediaProbe(format, streams);
    }
}

/// <summary>
/// ffprobe decides, ffmpeg converts (paths from <c>Media:FfmpegPath</c> / <c>Media:FfprobePath</c>, default: on PATH).
/// The copy is written as "name.play.mp4" (video) or "name.play.mp3" (audio) next to the original, through a
/// temporary file, so a half-written copy is never served.
/// </summary>
public class FfmpegMediaConverter(IConfiguration configuration) : IMediaConverter
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ConvertTimeout = TimeSpan.FromMinutes(90);

    private string Ffmpeg => configuration["Media:FfmpegPath"] is { Length: > 0 } p ? p : "ffmpeg";
    private string Ffprobe => configuration["Media:FfprobePath"] is { Length: > 0 } p ? p : "ffprobe";

    public async Task<MediaConversionResult> MakePlayableAsync(string inputPath, bool video, CancellationToken cancellationToken = default)
    {
        var probeRun = await RunAsync(Ffprobe,
            ["-v", "error", "-print_format", "json", "-show_format", "-show_streams", inputPath],
            ProbeTimeout, cancellationToken);
        if (probeRun.Missing)
            return MediaConversionResult.Missing("ffprobe is not installed.");
        if (probeRun.ExitCode != 0)
            return MediaConversionResult.Fail($"ffprobe could not read the file: {probeRun.ErrorTail}");

        MediaProbe probe;
        try
        {
            probe = WebPlayableMedia.ParseProbe(probeRun.Output);
        }
        catch (JsonException)
        {
            return MediaConversionResult.Fail("ffprobe output was not readable.");
        }

        var plan = WebPlayableMedia.Plan(probe, Path.GetExtension(inputPath), video);
        if (plan.KeepOriginal)
            return MediaConversionResult.AsIs();
        if (plan.Video == StreamAction.None && plan.Audio == StreamAction.None)
            return MediaConversionResult.Fail("The file has no sound or picture that can be played.");

        var toMp4 = plan.Video != StreamAction.None || video;
        var stem = Path.Combine(Path.GetDirectoryName(inputPath)!, Path.GetFileNameWithoutExtension(inputPath));
        var output = $"{stem}.play.{(toMp4 ? "mp4" : "mp3")}";
        var partial = output + ".part";

        var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-i", inputPath };
        if (plan.Video != StreamAction.None)
            args.AddRange(["-map", "0:v:0"]);
        if (plan.Audio != StreamAction.None)
            args.AddRange(["-map", plan.Video != StreamAction.None ? "0:a:0?" : "0:a:0"]);
        args.AddRange(["-sn", "-dn"]);
        if (plan.Video == StreamAction.Copy)
            args.AddRange(["-c:v", "copy"]);
        else if (plan.Video == StreamAction.Encode)
            args.AddRange([
                "-c:v", "libx264", "-preset", "veryfast", "-crf", "23", "-profile:v", "high", "-pix_fmt", "yuv420p",
                // At most 1080p wide, even sizes (H.264 needs them).
                "-vf", "scale='trunc(min(1920,iw)/2)*2':-2"
            ]);
        else
            args.Add("-vn");

        if (plan.Audio == StreamAction.Copy)
            args.AddRange(["-c:a", "copy"]);
        else if (plan.Audio == StreamAction.Encode)
            args.AddRange(toMp4
                ? ["-c:a", "aac", "-b:a", "160k", "-ac", "2"]
                : ["-c:a", "libmp3lame", "-b:a", "192k", "-ac", "2"]);

        if (toMp4)
            args.AddRange(["-movflags", "+faststart", "-f", "mp4"]);
        else
            args.AddRange(["-f", "mp3"]);
        args.Add(partial);

        var run = await RunAsync(Ffmpeg, args, ConvertTimeout, cancellationToken);
        if (run.Missing)
            return MediaConversionResult.Missing("ffmpeg is not installed.");
        if (run.ExitCode != 0 || !File.Exists(partial) || new FileInfo(partial).Length == 0)
        {
            TryDelete(partial);
            return MediaConversionResult.Fail($"ffmpeg failed: {run.ErrorTail}");
        }

        File.Move(partial, output, overwrite: true);
        return MediaConversionResult.Converted(output, toMp4 ? (plan.Video == StreamAction.None ? "audio/mp4" : "video/mp4") : "audio/mpeg");
    }

    private sealed record RunResult(int ExitCode, string Output, string ErrorTail, bool Missing);

    private static async Task<RunResult> RunAsync(string fileName, IEnumerable<string> args, TimeSpan timeout, CancellationToken ct)
    {
        var info = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in args)
            info.ArgumentList.Add(a);

        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            return new RunResult(-1, "", "", Missing: true);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(ct);
        var stderr = process.StandardError.ReadToEndAsync(ct);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            if (ct.IsCancellationRequested)
                throw;
            return new RunResult(-1, "", "timed out", Missing: false);
        }

        var err = await stderr;
        var tail = err.Length > 600 ? err[^600..] : err;
        return new RunResult(process.ExitCode, await stdout, tail.Trim(), Missing: false);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
    }
}
