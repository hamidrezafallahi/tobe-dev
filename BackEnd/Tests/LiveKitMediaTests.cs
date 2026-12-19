using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Common.LiveKit;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Infrastructure.Services.LiveKit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>LiveKit media provider: token rules, grants, opaque names and the room sync — no LiveKit server needed.</summary>
public class LiveKitTokenUnitTests
{
    private static readonly string Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(36));

    private static LiveKitOptions Options(int ttlMinutes = 10) => new()
    {
        Url = "wss://livekit.example.test",
        ApiKey = "APItestkey",
        ApiSecret = Secret,
        TokenTtlMinutes = ttlMinutes,
    };

    private static LiveKitTokenFactory Factory(LiveKitOptions options, DateTimeOffset? now = null)
        => new(Microsoft.Extensions.Options.Options.Create(options), new FixedClock(now ?? DateTimeOffset.UtcNow));

    private static async Task<JsonWebToken> ValidateAsync(string token, LiveKitOptions options, bool validateLifetime = true)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = options.ApiKey,
            ValidateAudience = false,
            ValidateLifetime = validateLifetime,
            ClockSkew = TimeSpan.Zero,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.ApiSecret)),
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        return (JsonWebToken)result.SecurityToken;
    }

    [Fact]
    public void Grant_for_moderator_allows_microphone_camera_and_screen()
    {
        var grant = LiveKitGrant.For(moderator: true, hasAudio: false, hasVideo: false);
        Assert.True(grant.CanPublish);
        Assert.Equal(new[] { "microphone", "camera", "screen_share" }, grant.CanPublishSources);
        Assert.True(grant.CanSubscribe);
        Assert.False(grant.CanPublishData);
    }

    [Theory]
    [InlineData(false, false, false, new string[0])]
    [InlineData(true, false, true, new[] { "microphone" })]
    [InlineData(false, true, true, new[] { "camera" })]
    [InlineData(true, true, true, new[] { "microphone", "camera" })]
    public void Grant_for_student_follows_teacher_permission_and_never_includes_screen(
        bool hasAudio, bool hasVideo, bool canPublish, string[] sources)
    {
        var grant = LiveKitGrant.For(moderator: false, hasAudio, hasVideo);
        Assert.Equal(canPublish, grant.CanPublish);
        Assert.Equal(sources, grant.CanPublishSources);
        Assert.DoesNotContain("screen_share", grant.CanPublishSources);
    }

    [Fact]
    public async Task Token_is_signed_with_the_api_secret_and_carries_explicit_rights()
    {
        var options = Options();
        var token = Factory(options).CreateParticipantToken(
            "tobe-ls-7",
            "p_identity",
            new Dictionary<string, string> { ["uid"] = "42" },
            LiveKitGrant.For(false, hasAudio: true, hasVideo: false));

        var jwt = await ValidateAsync(token.Token, options);
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal("APItestkey", jwt.Issuer);
        Assert.Equal("p_identity", jwt.Subject);

        var payload = JsonDocument.Parse(Base64UrlEncoder.Decode(jwt.EncodedPayload)).RootElement;
        var video = payload.GetProperty("video");
        Assert.True(video.GetProperty("roomJoin").GetBoolean());
        Assert.Equal("tobe-ls-7", video.GetProperty("room").GetString());
        Assert.True(video.GetProperty("canPublish").GetBoolean());
        Assert.True(video.GetProperty("canSubscribe").GetBoolean());
        // LiveKit reads a missing flag as "allowed": these must be present and false.
        Assert.False(video.GetProperty("canPublishData").GetBoolean());
        Assert.False(video.GetProperty("canUpdateOwnMetadata").GetBoolean());
        Assert.Equal(new[] { "microphone" }, video.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));
        Assert.False(video.TryGetProperty("roomAdmin", out _));
        Assert.Equal("42", payload.GetProperty("attributes").GetProperty("uid").GetString());
        Assert.False(payload.TryGetProperty("name", out _));
        Assert.False(payload.TryGetProperty("metadata", out _));
    }

    [Fact]
    public async Task Token_without_publish_rights_says_so_explicitly()
    {
        var options = Options();
        var token = Factory(options).CreateParticipantToken(
            "tobe-ls-7", "p_x", new Dictionary<string, string>(), LiveKitGrant.For(false, false, false));
        var jwt = await ValidateAsync(token.Token, options);
        var video = JsonDocument.Parse(Base64UrlEncoder.Decode(jwt.EncodedPayload)).RootElement.GetProperty("video");
        Assert.False(video.GetProperty("canPublish").GetBoolean());
        Assert.False(video.TryGetProperty("canPublishSources", out _));
    }

    [Fact]
    public void Token_signed_with_another_secret_is_rejected()
    {
        var options = Options();
        var token = Factory(options).CreateParticipantToken("r", "p", new Dictionary<string, string>(), LiveKitGrant.For(true, true, true));
        var result = new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = options.ApiKey,
            ValidateAudience = false,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret + "-other-secret")),
        }).GetAwaiter().GetResult();
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(600, 60)]
    public async Task Token_lifetime_is_short_and_clamped(int configured, int expectedMinutes)
    {
        var options = Options(configured);
        var now = DateTimeOffset.UtcNow;
        var token = Factory(options, now).CreateParticipantToken("r", "p", new Dictionary<string, string>(), LiveKitGrant.For(true, true, true));
        var jwt = await ValidateAsync(token.Token, options);
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), jwt.ValidTo - jwt.ValidFrom);
        Assert.Equal(token.ExpiresAtUtc, jwt.ValidTo, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Expired_token_fails_validation()
    {
        var options = Options(10);
        var token = Factory(options, DateTimeOffset.UtcNow.AddMinutes(-11))
            .CreateParticipantToken("r", "p", new Dictionary<string, string>(), LiveKitGrant.For(true, true, true));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = options.ApiKey,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.ApiSecret)),
        });
        Assert.False(result.IsValid);
        Assert.IsType<SecurityTokenExpiredException>(result.Exception);
    }

    [Fact]
    public void Identity_is_stable_per_session_and_user_and_does_not_reveal_the_user()
    {
        var options = Options();
        var a = LiveKitNaming.ParticipantIdentity(options, 12, 345);
        Assert.Equal(a, LiveKitNaming.ParticipantIdentity(options, 12, 345));
        Assert.NotEqual(a, LiveKitNaming.ParticipantIdentity(options, 12, 346));
        Assert.NotEqual(a, LiveKitNaming.ParticipantIdentity(options, 13, 345));
        Assert.StartsWith("p_", a);
        Assert.DoesNotContain("345", a);
        Assert.Matches("^p_[A-Za-z0-9_-]{22}$", a);
        Assert.Equal("tobe-ls-12", LiveKitNaming.RoomName(options, 12));
    }

    [Theory]
    [InlineData("legacy", "wss://lk.test", "key", true, "legacy")]
    [InlineData("LiveKit", "wss://lk.test", "key", true, "livekit")]
    [InlineData("livekit", "https://lk.test", "key", true, "legacy")]
    [InlineData("livekit", "wss://lk.test", "", true, "legacy")]
    [InlineData("livekit", "wss://lk.test", "key", false, "legacy")]
    [InlineData("sfu", "wss://lk.test", "key", true, "legacy")]
    public void Provider_falls_back_to_legacy_unless_livekit_is_fully_configured(
        string requested, string url, string key, bool longSecret, string expected)
    {
        var resolver = new MediaProviderResolver(
            Microsoft.Extensions.Options.Options.Create(new MediaOptions { Provider = requested }),
            Microsoft.Extensions.Options.Options.Create(new LiveKitOptions
            {
                Url = url,
                ApiKey = key,
                ApiSecret = longSecret ? Secret : "short",
            }),
            NullLogger<MediaProviderResolver>.Instance);
        Assert.Equal(expected, resolver.Current);
    }

    [Fact]
    public void Api_base_is_derived_from_the_public_url_unless_set()
    {
        Assert.Equal("https://lk.example.test/", LiveKitSettings.ApiBase(new LiveKitOptions { Url = "wss://lk.example.test" }).ToString());
        Assert.Equal("http://localhost:7880/", LiveKitSettings.ApiBase(new LiveKitOptions { Url = "ws://localhost:7880" }).ToString());
        Assert.Equal("http://livekit:7880/", LiveKitSettings.ApiBase(new LiveKitOptions { Url = "wss://lk.example.test", ApiUrl = "http://livekit:7880" }).ToString());
    }

    [Fact]
    public async Task Room_service_posts_twirp_json_with_a_room_admin_token()
    {
        var options = Options();
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
        var client = new LiveKitRoomServiceClient(
            new HttpClient(handler),
            Microsoft.Extensions.Options.Options.Create(ApiUrlOptions),
            Factory(options),
            NullLogger<LiveKitRoomServiceClient>.Instance);

        Assert.True(await client.UpdateParticipantAsync("tobe-ls-3", "p_abc", LiveKitGrant.For(false, true, false), CancellationToken.None));

        var call = Assert.Single(handler.Calls);
        Assert.Equal("http://livekit:7880/twirp/livekit.RoomService/UpdateParticipant", call.Url);
        var body = JsonDocument.Parse(call.Body).RootElement;
        Assert.Equal("tobe-ls-3", body.GetProperty("room").GetString());
        Assert.Equal("p_abc", body.GetProperty("identity").GetString());
        var permission = body.GetProperty("permission");
        Assert.True(permission.GetProperty("canPublish").GetBoolean());
        Assert.False(permission.GetProperty("canPublishData").GetBoolean());
        Assert.Equal(new[] { "MICROPHONE" }, permission.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));

        var admin = await ValidateAsync(call.Bearer!, options);
        var video = JsonDocument.Parse(Base64UrlEncoder.Decode(admin.EncodedPayload)).RootElement.GetProperty("video");
        Assert.True(video.GetProperty("roomAdmin").GetBoolean());
        Assert.Equal("tobe-ls-3", video.GetProperty("room").GetString());
        Assert.True(admin.ValidTo - admin.ValidFrom <= TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Room_service_reports_missing_participant_and_unreachable_server_as_false()
    {
        var options = Options();
        var notFound = new LiveKitRoomServiceClient(
            new HttpClient(new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("{\"code\":\"not_found\",\"msg\":\"participant not found\"}")
            })),
            Microsoft.Extensions.Options.Options.Create(options),
            Factory(options),
            NullLogger<LiveKitRoomServiceClient>.Instance);
        Assert.False(await notFound.RemoveParticipantAsync("tobe-ls-3", "p_abc", CancellationToken.None));

        var down = new LiveKitRoomServiceClient(
            new HttpClient(new RecordingHandler(_ => throw new HttpRequestException("connection refused"))),
            Microsoft.Extensions.Options.Options.Create(options),
            Factory(options),
            NullLogger<LiveKitRoomServiceClient>.Instance);
        Assert.False(await down.DeleteRoomAsync("tobe-ls-3", CancellationToken.None));
    }

    private static LiveKitOptions ApiUrlOptions => new()
    {
        Url = "wss://livekit.example.test",
        ApiUrl = "http://livekit:7880",
        ApiKey = "APItestkey",
        ApiSecret = Secret,
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>Records server-to-server LiveKit calls instead of sending them.</summary>
public sealed class FakeLiveKitRoomService : ILiveKitRoomService
{
    public ConcurrentQueue<(string Method, string Room, string? Identity, LiveKitGrant? Grant)> Calls { get; } = new();

    public Task<bool> UpdateParticipantAsync(string room, string identity, LiveKitGrant grant, CancellationToken ct)
    {
        Calls.Enqueue(("UpdateParticipant", room, identity, grant));
        return Task.FromResult(true);
    }

    public Task<bool> RemoveParticipantAsync(string room, string identity, CancellationToken ct)
    {
        Calls.Enqueue(("RemoveParticipant", room, identity, null));
        return Task.FromResult(true);
    }

    public Task<bool> DeleteRoomAsync(string room, CancellationToken ct)
    {
        Calls.Enqueue(("DeleteRoom", room, null, null));
        return Task.FromResult(true);
    }
}

public sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<(string Url, string Body, string? Bearer)> Calls { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Calls.Add((request.RequestUri!.ToString(), body, request.Headers.Authorization?.Parameter));
        return respond(request);
    }
}

public class LiveKitApiFactory : InstituteApiFactory
{
    public static readonly string ApiSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(36));

    public FakeLiveKitRoomService Rooms { get; } = new();

    protected override IReadOnlyDictionary<string, string?> ExtraConfig => new Dictionary<string, string?>
    {
        ["Media:Provider"] = "livekit",
        ["LiveKit:Url"] = "wss://livekit.example.test",
        ["LiveKit:ApiKey"] = "APItestkey",
        ["LiveKit:ApiSecret"] = ApiSecret,
        ["LiveKit:TokenTtlMinutes"] = "10",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ILiveKitRoomService>();
            services.AddSingleton<ILiveKitRoomService>(Rooms);
        });
    }
}

/// <summary>Token endpoint against the real API (SQLite): authentication, membership, admission, rights and sync.</summary>
public class LiveKitTokenEndpointTests : IClassFixture<LiveKitApiFactory>
{
    private readonly LiveKitApiFactory _factory;
    private readonly HttpClient _client;

    public LiveKitTokenEndpointTests(LiveKitApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Media_provider_reports_livekit_when_configured()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var json = await JsonAsync(await SendAsync(student, HttpMethod.Get, "/api/LiveSessions/media-provider"));
        Assert.Equal("livekit", json.GetProperty("data").GetProperty("provider").GetString());
    }

    [Fact]
    public async Task Teacher_gets_a_short_lived_moderator_token_for_the_server_chosen_room()
    {
        var (teacher, _, sessionId, _, _) = await ClassWithStudentAsync();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join")).StatusCode);

        var res = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("no-store", res.Headers.CacheControl?.ToString() ?? "");
        var data = (await JsonAsync(res)).GetProperty("data");

        Assert.Equal("wss://livekit.example.test", data.GetProperty("serverUrl").GetString());
        Assert.Equal($"tobe-ls-{sessionId}", data.GetProperty("roomName").GetString());
        Assert.Matches("^p_[A-Za-z0-9_-]{22}$", data.GetProperty("identity").GetString());
        Assert.Equal(new[] { "microphone", "camera", "screen_share" },
            data.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));

        var raw = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain(LiveKitApiFactory.ApiSecret, raw);
        Assert.DoesNotContain("teacher@institute.local", raw);

        var jwt = new JsonWebToken(data.GetProperty("token").GetString());
        Assert.Equal(data.GetProperty("identity").GetString(), jwt.Subject);
        Assert.True(jwt.ValidTo - jwt.ValidFrom <= TimeSpan.FromMinutes(10));
        var claims = JsonDocument.Parse(Base64UrlEncoder.Decode(jwt.EncodedPayload)).RootElement;
        Assert.Equal($"tobe-ls-{sessionId}", claims.GetProperty("video").GetProperty("room").GetString());
        Assert.False(claims.TryGetProperty("name", out _));
    }

    [Fact]
    public async Task Student_starts_with_mic_and_camera_but_never_the_screen()
    {
        var (_, student, sessionId, _, _) = await ClassWithStudentAsync();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join")).StatusCode);

        var data = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token"))).GetProperty("data");
        Assert.True(data.GetProperty("canPublish").GetBoolean());
        Assert.Equal(new[] { "microphone", "camera" }, data.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Student_the_teacher_turned_off_gets_a_subscribe_only_token()
    {
        var (teacher, student, sessionId, studentId, _) = await ClassWithStudentAsync();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join")).StatusCode);
        var turnOff = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/participants/{studentId}/media",
            new { hasAudio = false, hasVideo = false });
        Assert.Equal(HttpStatusCode.OK, turnOff.StatusCode);

        var data = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token"))).GetProperty("data");
        Assert.False(data.GetProperty("canPublish").GetBoolean());
        Assert.Empty(data.GetProperty("canPublishSources").EnumerateArray());
        var video = JsonDocument.Parse(Base64UrlEncoder.Decode(new JsonWebToken(data.GetProperty("token").GetString()).EncodedPayload))
            .RootElement.GetProperty("video");
        Assert.False(video.GetProperty("canPublish").GetBoolean());
        Assert.True(video.GetProperty("canSubscribe").GetBoolean());
    }

    [Fact]
    public async Task Teacher_grant_updates_the_livekit_participant_and_later_tokens()
    {
        var (teacher, student, sessionId, studentId, _) = await ClassWithStudentAsync();
        await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        var identity = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")))
            .GetProperty("data").GetProperty("identity").GetString();

        var grant = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/participants/{studentId}/media",
            new { hasAudio = true, hasVideo = false });
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);

        var update = _factory.Rooms.Calls.Last(c => c.Method == "UpdateParticipant" && c.Identity == identity);
        Assert.Equal($"tobe-ls-{sessionId}", update.Room);
        Assert.Equal(new[] { "microphone" }, update.Grant!.CanPublishSources);

        var data = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token"))).GetProperty("data");
        Assert.Equal(new[] { "microphone" }, data.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(identity, data.GetProperty("identity").GetString());
    }

    [Fact]
    public async Task Student_cannot_get_teacher_rights_by_granting_themselves()
    {
        var (teacher, student, sessionId, studentId, _) = await ClassWithStudentAsync();
        await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/participants/{studentId}/media",
            new { hasAudio = false, hasVideo = false });

        var self = await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/participants/{studentId}/media",
            new { hasAudio = true, hasVideo = true });
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);

        var data = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token"))).GetProperty("data");
        Assert.False(data.GetProperty("canPublish").GetBoolean());
        Assert.DoesNotContain("screen_share", data.GetProperty("canPublishSources").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Token_is_refused_to_anyone_who_is_not_an_admitted_participant()
    {
        var (_, student, sessionId, _, _) = await ClassWithStudentAsync();

        // Not authenticated.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.PostAsync($"/api/LiveSessions/{sessionId}/livekit-token", null)).StatusCode);
        // Enrolled but never joined the class.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")).StatusCode);
        // No such session.
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(student, HttpMethod.Post, "/api/LiveSessions/987654/livekit-token")).StatusCode);
    }

    [Fact]
    public async Task Student_of_another_class_cannot_get_a_token_for_this_room()
    {
        var (_, _, sessionId, _, director) = await ClassWithStudentAsync();
        var outsiderId = await CreateStudentAsync(director);
        var outsider = await LoginAsync(await StudentEmailAsync(director, outsiderId), "Student#12345");

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(outsider, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(outsider, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")).StatusCode);
    }

    [Fact]
    public async Task Student_waiting_for_admission_gets_no_token()
    {
        var (teacher, student, sessionId, _, _) = await ClassWithStudentAsync();
        await using var teacherHub = BuildHub(teacher);
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("SetWaitingRoom", true);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join")).StatusCode);
        var res = await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Contains("admission", await res.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Kicked_student_is_removed_from_livekit_and_gets_no_new_token()
    {
        var (teacher, student, sessionId, studentId, _) = await ClassWithStudentAsync();
        await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        var identity = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")))
            .GetProperty("data").GetProperty("identity").GetString();

        await using var teacherHub = BuildHub(teacher);
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("Kick", studentId);

        Assert.Contains(_factory.Rooms.Calls, c => c.Method == "RemoveParticipant" && c.Identity == identity);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")).StatusCode);

        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Mute_all_revokes_student_microphones_on_the_media_server()
    {
        var (teacher, student, sessionId, studentId, _) = await ClassWithStudentAsync();
        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("SetMediaPermission", studentId, true, true);
        var identity = (await JsonAsync(await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")))
            .GetProperty("data").GetProperty("identity").GetString();

        await teacherHub.InvokeAsync("MuteAll");

        var last = _factory.Rooms.Calls.Last(c => c.Method == "UpdateParticipant" && c.Identity == identity);
        Assert.Equal(new[] { "camera" }, last.Grant!.CanPublishSources);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Closing_the_session_deletes_the_room_and_stops_new_tokens()
    {
        var (teacher, _, sessionId, _, _) = await ClassWithStudentAsync();
        await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close")).StatusCode);
        Assert.Contains(_factory.Rooms.Calls, c => c.Method == "DeleteRoom" && c.Room == $"tobe-ls-{sessionId}");
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/livekit-token")).StatusCode);
    }

    private async Task<(string Teacher, string Student, int SessionId, int StudentId, string Director)> ClassWithStudentAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");
        return (teacher, student, sessionId, studentId, director);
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

    private async Task EnrollAsync(string token, int classId, int studentUserId)
        => (await SendAsync(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId })).EnsureSuccessStatusCode();

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"lk{Guid.NewGuid():N}"[..12] + "@institute.local";
        var res = await SendAsync(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "LiveKit",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> StudentEmailAsync(string directorToken, int userId)
        => (await JsonAsync(await SendAsync(directorToken, HttpMethod.Get, $"/api/Users/{userId}")))
            .GetProperty("data").GetProperty("email").GetString()!;

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await JsonAsync(await SendAsync(token, HttpMethod.Get, "/api/Terms"));
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        var res = await SendAsync(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"LK {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        });
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> FindUserIdAsync(string token, string role)
        => (await JsonAsync(await SendAsync(token, HttpMethod.Get, $"/api/Users?role={role}")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();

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

/// <summary>Without Media:Provider=livekit nothing changes: legacy is reported and no LiveKit token is issued.</summary>
public class LiveKitDisabledTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public LiveKitDisabledTests(InstituteApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Default_provider_is_legacy_and_token_endpoint_refuses()
    {
        var login = await _client.PostAsJsonAsync("/api/Identity/login", new { email = "teacher@institute.local", password = "ChangeMe!123" });
        var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("accessToken").GetString()!;

        using var get = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/media-provider");
        get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var provider = JsonDocument.Parse(await (await _client.SendAsync(get)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("legacy", provider.GetProperty("data").GetProperty("provider").GetString());

        using var post = new HttpRequestMessage(HttpMethod.Post, "/api/LiveSessions/1/livekit-token");
        post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(post)).StatusCode);
    }
}
