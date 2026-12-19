using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Infrastructure.Services.LiveKit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Media__SharedPlayback: when the teacher's file plays on the server, and what the bot is told.</summary>
public class SharedPlaybackResolverTests
{
    private sealed class Provider(bool liveKit) : IMediaProviderResolver
    {
        public string Current => liveKit ? MediaOptions.LiveKit : MediaOptions.Legacy;
        public bool LiveKitEnabled => liveKit;
    }

    private static SharedPlaybackResolver Resolve(string? mode, bool liveKit, string botUrl) => new(
        Options.Create(new MediaOptions { SharedPlayback = mode! }),
        Options.Create(new MediaBotOptions { Url = botUrl }),
        new Provider(liveKit),
        NullLogger<SharedPlaybackResolver>.Instance);

    [Theory]
    [InlineData(null, true, "http://media-bot:8090", "client")]
    [InlineData("", true, "http://media-bot:8090", "client")]
    [InlineData("client", true, "http://media-bot:8090", "client")]
    [InlineData("server", true, "http://media-bot:8090", "server")]
    [InlineData(" Server ", true, "http://media-bot:8090", "server")]
    [InlineData("server", false, "http://media-bot:8090", "client")]
    [InlineData("server", true, "", "client")]
    [InlineData("server", true, "media-bot:8090", "client")]
    [InlineData("loud", true, "http://media-bot:8090", "client")]
    public void Server_only_with_livekit_and_a_bot_address(string? mode, bool liveKit, string botUrl, string expected)
    {
        var resolver = Resolve(mode, liveKit, botUrl);
        Assert.Equal(expected, resolver.Current);
        Assert.Equal(expected == "server", resolver.ServerPlayback);
    }

    [Fact]
    public void Media_bot_grant_publishes_only_the_shared_file()
    {
        var grant = LiveKitGrant.ForMediaBot();
        Assert.True(grant.CanPublish);
        Assert.Equal(new[] { "screen_share", "screen_share_audio" }, grant.CanPublishSources);
        Assert.False(grant.CanPublishData);
    }
}

public class MediaBotClientTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void Signature_matches_the_bot()
    {
        // Same vector as MediaBot/src/auth.js sign(...).
        Assert.Equal(
            "7e772556fb9086e0581f6c30947fa8349493f12bb1ef8edd5863c82b6812cf47",
            MediaBotClient.Sign(Secret, "1800000000", "POST", "/players/stop", "{\"room\":\"tobe-ls-7\"}"));
    }

    private static (MediaBotClient Client, RecordingHandler Handler) Build(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new RecordingHandler(respond);
        var liveKit = Options.Create(new LiveKitOptions
        {
            Url = "wss://livekit.example.test",
            ApiKey = "APItestkey",
            ApiSecret = Secret,
        });
        var tokens = new LiveKitTokenFactory(liveKit, TimeProvider.System);
        var client = new MediaBotClient(
            new HttpClient(handler),
            Options.Create(new MediaBotOptions { Url = "http://media-bot:8090/" }),
            liveKit,
            tokens,
            TimeProvider.System,
            NullLogger<MediaBotClient>.Instance);
        return (client, handler);
    }

    [Fact]
    public async Task Start_sends_a_signed_request_with_a_publish_only_bot_token()
    {
        HttpRequestMessage? seen = null;
        var (client, handler) = Build(req =>
        {
            seen = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"durationSec\":61.5,\"hasAudio\":true,\"hasVideo\":false}", Encoding.UTF8, "application/json"),
            };
        });

        var info = await client.StartAsync(7, "/uploads/library/a.mp3", 0, playing: false, CancellationToken.None);

        Assert.Equal(new ServerMediaInfo(61.5, true, false), info);
        var call = Assert.Single(handler.Calls);
        Assert.Equal("http://media-bot:8090/players/start", call.Url);
        var timestamp = seen!.Headers.GetValues(MediaBotClient.TimestampHeader).Single();
        Assert.Equal(
            MediaBotClient.Sign(Secret, timestamp, "POST", "/players/start", call.Body),
            seen.Headers.GetValues(MediaBotClient.SignatureHeader).Single());

        var body = JsonDocument.Parse(call.Body).RootElement;
        Assert.Equal("tobe-ls-7", body.GetProperty("room").GetString());
        Assert.Equal("/uploads/library/a.mp3", body.GetProperty("file").GetString());
        var jwt = new JsonWebToken(body.GetProperty("token").GetString());
        Assert.Equal("media_7", jwt.Subject);
        var video = JsonDocument.Parse(jwt.GetPayloadValue<object>("video").ToString()!).RootElement;
        Assert.Equal("tobe-ls-7", video.GetProperty("room").GetString());
        Assert.Equal(new[] { "screen_share", "screen_share_audio" },
            video.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()).ToArray());
        var attributes = JsonDocument.Parse(jwt.GetPayloadValue<object>("attributes").ToString()!).RootElement;
        Assert.Equal("media", attributes.GetProperty("role").GetString());
    }

    [Fact]
    public async Task A_refusing_or_absent_bot_is_reported_not_thrown()
    {
        var (refusing, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity) { Content = new StringContent("{\"error\":\"no audio\"}") });
        Assert.Null(await refusing.StartAsync(1, "/uploads/x.pdf", 0, false, CancellationToken.None));
        Assert.False(await refusing.ControlAsync(1, "play", 3, CancellationToken.None));

        var (absent, _) = Build(_ => throw new HttpRequestException("connection refused"));
        Assert.Null(await absent.StartAsync(1, "/uploads/a.mp3", 0, false, CancellationToken.None));
        Assert.False(await absent.StopAsync(1, CancellationToken.None));
    }
}

public sealed class FakeServerMediaPlayer : IServerMediaPlayer
{
    public ConcurrentQueue<(string Method, int SessionId, string? Detail, double Position)> Calls { get; } = new();
    public ServerMediaInfo? StartResult { get; set; } = new(42.5, true, true);

    public Task<ServerMediaInfo?> StartAsync(int sessionId, string filePath, double position, bool playing, CancellationToken ct)
    {
        Calls.Enqueue(("Start", sessionId, filePath, position));
        return Task.FromResult(StartResult);
    }

    public Task<bool> ControlAsync(int sessionId, string action, double position, CancellationToken ct)
    {
        Calls.Enqueue(("Control", sessionId, action, position));
        return Task.FromResult(true);
    }

    public Task<bool> StopAsync(int sessionId, CancellationToken ct)
    {
        Calls.Enqueue(("Stop", sessionId, null, 0));
        return Task.FromResult(true);
    }
}

public class ServerPlaybackApiFactory : LiveKitApiFactory
{
    public FakeServerMediaPlayer Player { get; } = new();

    protected override IReadOnlyDictionary<string, string?> ExtraConfig => new Dictionary<string, string?>(base.ExtraConfig)
    {
        ["Media:SharedPlayback"] = "server",
        ["MediaBot:Url"] = "http://media-bot.test:8090",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IServerMediaPlayer>();
            services.AddSingleton<IServerMediaPlayer>(Player);
        });
    }
}

/// <summary>The hub with Media__SharedPlayback=server: teacher-only control reaches the bot, the room is told "server".</summary>
public class ServerPlaybackHubTests : IClassFixture<ServerPlaybackApiFactory>
{
    private readonly ServerPlaybackApiFactory _factory;
    private readonly HttpClient _client;

    public ServerPlaybackHubTests(ServerPlaybackApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Teacher_plays_audio_on_the_server_and_students_are_told_so()
    {
        var (teacher, student, sessionId) = await ClassWithStudentAsync();
        var audioId = await CreateLibraryItemAsync(teacher, "Listening 1", 1, "/uploads/library/listening-1.mp3", "audio/mpeg");

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        var started = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<JsonElement>("ClassroomMediaStarted", p => started.TrySetResult(p));
        studentHub.On<JsonElement>("ClassroomMediaPlaybackState", p =>
        {
            if (p.GetProperty("action").GetString() == "play") playback.TrySetResult(p);
        });
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await Assert.ThrowsAsync<HubException>(() => studentHub.InvokeAsync("StartClassroomMedia", audioId));
        Assert.DoesNotContain(_factory.Player.Calls, c => c.SessionId == sessionId);

        await teacherHub.InvokeAsync("StartClassroomMedia", audioId);
        var payload = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("server", payload.GetProperty("delivery").GetString());
        Assert.Equal(42.5, payload.GetProperty("durationSec").GetDouble());
        Assert.Contains(_factory.Player.Calls, c => c is { Method: "Start", Detail: "/uploads/library/listening-1.mp3" } && c.SessionId == sessionId);

        await teacherHub.InvokeAsync("SetClassroomMediaPlayback", "play", 12.0, 1L);
        await playback.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains(_factory.Player.Calls, c => c is { Method: "Control", Detail: "play", Position: 12.0 } && c.SessionId == sessionId);
        await Assert.ThrowsAsync<HubException>(() => studentHub.InvokeAsync("SetClassroomMediaPlayback", "pause", 13.0, 2L));

        await teacherHub.InvokeAsync("StopClassroomMedia");
        Assert.Contains(_factory.Player.Calls, c => c.Method == "Stop" && c.SessionId == sessionId);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Pdf_stays_in_the_browser_and_a_failed_bot_falls_back_to_browser_playback()
    {
        var (teacher, _, sessionId) = await ClassWithStudentAsync();
        var pdfId = await CreateLibraryItemAsync(teacher, "Worksheet", 0, "/uploads/library/w.pdf", "application/pdf");
        var videoId = await CreateLibraryItemAsync(teacher, "Clip", 2, "/uploads/library/clip.mp4", "video/mp4");

        await using var teacherHub = BuildHub(teacher);
        var payloads = new ConcurrentQueue<JsonElement>();
        teacherHub.On<JsonElement>("ClassroomMediaStarted", p => payloads.Enqueue(p));
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("StartClassroomMedia", pdfId);
        Assert.DoesNotContain(_factory.Player.Calls, c => c.SessionId == sessionId);

        _factory.Player.StartResult = null;
        try
        {
            await teacherHub.InvokeAsync("StartClassroomMedia", videoId);
        }
        finally
        {
            _factory.Player.StartResult = new ServerMediaInfo(42.5, true, true);
        }
        Assert.Contains(_factory.Player.Calls, c => c.Method == "Start" && c.SessionId == sessionId);

        await WaitUntilAsync(() => payloads.Count >= 2);
        Assert.All(payloads, p => Assert.Equal("client", p.GetProperty("delivery").GetString()));

        // Browser playback: play/pause never reach the bot.
        await teacherHub.InvokeAsync("SetClassroomMediaPlayback", "play", 1.0, 1L);
        Assert.DoesNotContain(_factory.Player.Calls, c => c.Method == "Control" && c.SessionId == sessionId);

        await teacherHub.InvokeAsync("LeaveRoom");
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(50);
        Assert.True(condition());
    }

    private async Task<(string Teacher, string Student, int SessionId)> ClassWithStudentAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Users?role=Teacher")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();
        var terms = await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Terms"));
        var created = await SendAsync(director, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"SP {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32(),
            teacherUserId = teacherId,
            capacity = 10
        });
        created.EnsureSuccessStatusCode();
        var classId = (await JsonAsync(created)).GetProperty("data").GetProperty("id").GetInt32();

        var email = $"sp{Guid.NewGuid():N}"[..12] + "@institute.local";
        var user = await SendAsync(director, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Server",
    lastName = "Playback Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        user.EnsureSuccessStatusCode();
        var studentId = (await JsonAsync(user)).GetProperty("data").GetProperty("id").GetInt32();
        (await SendAsync(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId })).EnsureSuccessStatusCode();

        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(email, "Student#12345");
        return (teacher, student, sessionId);
    }

    private async Task<int> CreateLibraryItemAsync(string token, string title, int mediaType, string filePath, string mimeType)
    {
        var res = await SendAsync(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "server playback",
            mediaType,
            filePath,
            mimeType
        });
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").GetProperty("id").GetInt32();
    }

    private HubConnection BuildHub(string token)
    {
        var hubUrl = new Uri(_client.BaseAddress!, "/hubs/classroom");
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = await JsonAsync(res);
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        return await _client.SendAsync(req);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage res)
        => JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
}
