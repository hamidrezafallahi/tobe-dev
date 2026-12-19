using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// P084 Gate E — Join success ≥ 95% internal + mute/kick/lock + TURN/rejoin checklist.
/// </summary>
public class GateEIntegrationTests : IClassFixture<InstituteApiFactory>
{
    private const int SessionAttempts = 20;
    private const double MinJoinSuccessPercent = 95.0;

    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public GateEIntegrationTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P084_Join_success_rate_at_least_95_percent_internal()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await AssertIceServersAsync(teacher);

        var occurrenceIds = await TestOccurrenceHelper.CreateOccurrenceBatchAsync(
            _client, teacher, classId, SessionAttempts);

        var attempted = 0;
        var succeeded = 0;
        var failures = new List<string>();

        for (var i = 0; i < SessionAttempts; i++)
        {
            attempted++;
            var sessionId = 0;
            try
            {
                sessionId = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(
                    _client, teacher, classId, occurrenceIds[i]);

                await using var teacherHub = BuildHub(teacher);
                await using var studentHub = BuildHub(studentToken);
                var teacherState = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var studentState = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                teacherHub.On<object>("RoomState", _ => teacherState.TrySetResult(true));
                studentHub.On<object>("RoomState", _ => studentState.TrySetResult(true));

                await teacherHub.StartAsync();
                await studentHub.StartAsync();
                await teacherHub.InvokeAsync("JoinRoom", sessionId);
                await studentHub.InvokeAsync("JoinRoom", sessionId);
                await teacherState.Task.WaitAsync(TimeSpan.FromSeconds(8));
                await studentState.Task.WaitAsync(TimeSpan.FromSeconds(8));

                await teacherHub.InvokeAsync("LeaveRoom");
                await studentHub.InvokeAsync("LeaveRoom");

                using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
                (await _client.SendAsync(close)).EnsureSuccessStatusCode();
                succeeded++;
            }
            catch (Exception ex)
            {
                failures.Add($"#{i + 1} id={sessionId}: {ex.Message}");
                if (sessionId > 0)
                {
                    try
                    {
                        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
                        await _client.SendAsync(close);
                    }
                    catch { /* best effort */ }
                }
            }
        }

        var rate = attempted == 0 ? 0 : (double)succeeded / attempted * 100.0;
        var report = new
        {
            phase = "P084",
            gate = "E",
            sessionAttempts = attempted,
            joinSuccesses = succeeded,
            joinSuccessRatePercent = Math.Round(rate, 2),
            minRequiredPercent = MinJoinSuccessPercent,
            failures
        };
        Console.WriteLine("P084_GATE_E_JOIN_REPORT " + JsonSerializer.Serialize(report));

        Assert.Equal(SessionAttempts, attempted);
        Assert.True(
            rate >= MinJoinSuccessPercent,
            $"Join success {rate}% < {MinJoinSuccessPercent}% required for Gate E. Failures: {string.Join("; ", failures)}");
    }

    [Fact]
    public async Task P084_Mute_one_and_kick_lock_controls_apply()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await OpenSessionAsync(teacher, classId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        var muted = new TaskCompletionSource<(int UserId, bool HasAudio)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var kicked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("MediaPermissionChanged", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            muted.TrySetResult((
                json.GetProperty("userId").GetInt32(),
                json.GetProperty("hasAudio").GetBoolean()));
        });
        studentHub.On<object>("Kicked", _ => kicked.TrySetResult());

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("SetMediaPermission", studentId, false, true);
        var muteEvt = await muted.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, muteEvt.UserId);
        Assert.False(muteEvt.HasAudio);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.False(row.HasAudio);
        }

        await teacherHub.InvokeAsync("Kick", studentId);
        await kicked.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await using var blockedHub = BuildHub(studentToken);
        await blockedHub.StartAsync();
        var blockedEx = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => blockedHub.InvokeAsync("JoinRoom", sessionId));
        Assert.Contains("removed", blockedEx.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("UnlockJoin");
        await using var allowedHub = BuildHub(studentToken);
        await allowedHub.StartAsync();
        await allowedHub.InvokeAsync("JoinRoom", sessionId);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId);
            Assert.False(row.IsKicked);
            Assert.Null(row.LeftAt);
        }

        await teacherHub.InvokeAsync("LeaveRoom");
        await allowedHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P084_Turn_present_and_hub_rejoin_after_leave()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await OpenSessionAsync(teacher, classId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await AssertIceServersAsync(teacher);

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        var firstJoin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("RoomState", _ => firstJoin.TrySetResult());

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await firstJoin.Task.WaitAsync(TimeSpan.FromSeconds(8));

        // Reconnect proxy (Gate E checklist): leave then rejoin same open session.
        await studentHub.InvokeAsync("LeaveRoom");
        await studentHub.StopAsync();

        await using var rejoinHub = BuildHub(studentToken);
        var rejoined = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rejoinHub.On<object>("RoomState", _ => rejoined.TrySetResult());
        await rejoinHub.StartAsync();
        await rejoinHub.InvokeAsync("JoinRoom", sessionId);
        await rejoined.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await teacherHub.InvokeAsync("LeaveRoom");
        await rejoinHub.InvokeAsync("LeaveRoom");
    }

    private async Task AssertIceServersAsync(string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/ice-servers");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var servers = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("iceServers").EnumerateArray().ToList();
        Assert.Contains(servers, s => s.GetProperty("urls").GetString()!
            .StartsWith("stun:", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(servers, s => s.GetProperty("urls").GetString()!
            .StartsWith("turn:", StringComparison.OrdinalIgnoreCase));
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

    private Task<int> OpenSessionAsync(string teacherToken, int classId)
        => TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacherToken, classId);

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"ge{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Gate",
    lastName = "E Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> StudentEmailAsync(string directorToken, int userId)
    {
        var json = await GetJsonAsync(directorToken, $"/api/Users/{userId}");
        return json.GetProperty("data").GetProperty("email").GetString()!;
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"GE {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> FindUserIdAsync(string token, string role)
    {
        var json = await GetJsonAsync(token, $"/api/Users?role={role}");
        return json.GetProperty("data")[0].GetProperty("id").GetInt32();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetJsonAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object? body)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        else if (method != HttpMethod.Get)
            req.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
