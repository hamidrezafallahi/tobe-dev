using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Class audio/video get a copy that plays on every device; players load it through Library/{id}/play.</summary>
public class MediaPlaybackTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public MediaPlaybackTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static MediaProbe Probe(string format, params (string Type, string Codec, string? Pix, string? Profile)[] streams) =>
        new(format, streams.Select(s => new MediaProbeStream(s.Type, s.Codec, s.Pix, s.Profile, false)).ToList());

    [Fact]
    public void Files_that_play_everywhere_are_kept_and_the_rest_converted_only_where_needed()
    {
        const string mp4 = "mov,mp4,m4a,3gp,3g2,mj2";
        var h264 = ("video", "h264", (string?)"yuv420p", (string?)"High");
        var aac = ("audio", "aac", (string?)null, (string?)"LC");

        Assert.True(WebPlayableMedia.Plan(Probe(mp4, h264, aac), ".mp4", video: true).KeepOriginal);
        // iPhone video: HEVC picture re-encoded, AAC sound copied.
        Assert.Equal(new PlaybackPlan(false, StreamAction.Encode, StreamAction.Copy),
            WebPlayableMedia.Plan(Probe(mp4, ("video", "hevc", "yuv420p", "Main"), aac), ".mov", video: true));
        // Playable streams in a .mov/.mkv: only re-packed.
        Assert.Equal(new PlaybackPlan(false, StreamAction.Copy, StreamAction.Copy),
            WebPlayableMedia.Plan(Probe(mp4, h264, aac), ".mov", video: true));
        Assert.Equal(new PlaybackPlan(false, StreamAction.Copy, StreamAction.Encode),
            WebPlayableMedia.Plan(Probe("matroska,webm", h264, ("audio", "opus", null, null)), ".mkv", video: true));
        // 10-bit H.264 does not decode on many phones.
        Assert.Equal(StreamAction.Encode,
            WebPlayableMedia.Plan(Probe(mp4, ("video", "h264", "yuv420p10le", "High 10"), aac), ".mp4", video: true).Video);

        Assert.True(WebPlayableMedia.Plan(Probe("mp3", ("audio", "mp3", null, null)), ".mp3", video: false).KeepOriginal);
        Assert.True(WebPlayableMedia.Plan(Probe(mp4, aac), ".m4a", video: false).KeepOriginal);
        Assert.True(WebPlayableMedia.Plan(Probe("wav", ("audio", "pcm_s16le", null, null)), ".wav", video: false).KeepOriginal);
        foreach (var (format, codec, ext) in new[] { ("ogg", "opus", ".ogg"), (mp4, "amr_nb", ".amr"), ("asf", "wmav2", ".wma"), ("flac", "flac", ".flac") })
            Assert.Equal(new PlaybackPlan(false, StreamAction.None, StreamAction.Encode),
                WebPlayableMedia.Plan(Probe(format, ("audio", codec, null, null)), ext, video: false));
        // An Android voice note saved as "video" (.3gp, sound only) becomes an audio-only MP4.
        Assert.Equal(new PlaybackPlan(false, StreamAction.None, StreamAction.Encode),
            WebPlayableMedia.Plan(Probe(mp4, ("audio", "amr_nb", null, null)), ".3gp", video: true));
    }

    [Fact]
    public async Task Ffmpeg_converts_files_browsers_cannot_play_and_leaves_playable_ones()
    {
        if (!ToolInstalled("ffmpeg"))
            return; // conversion itself needs ffmpeg (installed in the Docker images)
        var dir = Directory.CreateTempSubdirectory("li-media-").FullName;
        try
        {
            var converter = new FfmpegMediaConverter(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

            var ogg = Path.Combine(dir, "voice.ogg");
            Ffmpeg("-f", "lavfi", "-i", "sine=frequency=440:duration=1", "-c:a", "libopus", ogg);
            var audio = await converter.MakePlayableAsync(ogg, video: false);
            Assert.True(audio.Ok, audio.Error);
            Assert.Equal(Path.Combine(dir, "voice.play.mp3"), audio.OutputPath);
            Assert.Equal("audio/mpeg", audio.MimeType);

            var avi = Path.Combine(dir, "old.avi");
            Ffmpeg("-f", "lavfi", "-i", "testsrc=duration=1:size=320x240:rate=15", "-f", "lavfi", "-i", "sine=duration=1",
                "-c:v", "mpeg4", "-c:a", "libmp3lame", "-shortest", avi);
            var video = await converter.MakePlayableAsync(avi, video: true);
            Assert.True(video.Ok, video.Error);
            Assert.Equal("video/mp4", video.MimeType);
            Assert.Contains("\"codec_name\": \"h264\"", Probe(video.OutputPath!));

            var mp4 = Path.Combine(dir, "fine.mp4");
            Ffmpeg("-f", "lavfi", "-i", "testsrc=duration=1:size=320x240:rate=15", "-f", "lavfi", "-i", "sine=duration=1",
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", mp4);
            var keep = await converter.MakePlayableAsync(mp4, video: true);
            Assert.True(keep.Ok, keep.Error);
            Assert.Null(keep.OutputPath);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Players_get_the_converted_copy_once_it_is_ready()
    {
        if (!ToolInstalled("ffmpeg"))
            return;
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var source = Path.Combine(Directory.CreateTempSubdirectory("li-up-").FullName, "dialogue.ogg");
        Ffmpeg("-f", "lavfi", "-i", "sine=frequency=330:duration=1", "-c:a", "libopus", source);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Airport dialogue"), "title");
        var file = new ByteArrayContent(await File.ReadAllBytesAsync(source));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", "dialogue.ogg");
        using var upload = new HttpRequestMessage(HttpMethod.Post, "/api/Library/upload") { Content = form };
        upload.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var uploaded = await _client.SendAsync(upload);
        uploaded.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();

        // Before conversion: the original, typed by its extension rather than "application/octet-stream".
        var before = await GetAsync(director, $"/api/Library/{id}/play");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.EndsWith("/ogg", before.Content.Headers.ContentType?.MediaType);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var converter = scope.ServiceProvider.GetRequiredService<IMediaConverter>();
            var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            for (var i = 0; i < 20; i++)
            {
                var done = await LibraryPlayback.ConvertNextAsync(db, converter, env, NullLogger.Instance, CancellationToken.None);
                if (done is null || done.Id == id)
                {
                    Assert.Equal(PlaybackStatus.Ready, done?.PlaybackStatus);
                    break;
                }
            }
        }

        var after = await GetAsync(director, $"/api/Library/{id}/play");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal("audio/mpeg", after.Content.Headers.ContentType?.MediaType);
        // Download still gives the file as it was uploaded.
        var original = await GetAsync(director, $"/api/Library/{id}/download");
        Assert.Equal(await File.ReadAllBytesAsync(source), await original.Content.ReadAsByteArrayAsync());
    }

    private static bool ToolInstalled(string name)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(name, "-version") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
            p!.WaitForExit(10000);
            return p.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    private static void Ffmpeg(params string[] args)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in new[] { "-hide_banner", "-loglevel", "error", "-y" }.Concat(args))
            info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, err);
    }

    private static string Probe(string path)
    {
        var info = new ProcessStartInfo("ffprobe") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "-v", "error", "-print_format", "json", "-show_streams", path })
            info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var json = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return json;
    }

    private async Task<HttpResponseMessage> GetAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }
}
