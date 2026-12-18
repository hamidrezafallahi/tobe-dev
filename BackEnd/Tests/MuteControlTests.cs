using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P071 — Teacher mute-all / mute one; control must apply.</summary>
public class MuteControlTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public MuteControlTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P071_Teacher_mutes_one_student_and_event_applies()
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
        var mutedTcs = new TaskCompletionSource<(int UserId, bool HasAudio)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("MediaPermissionChanged", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            mutedTcs.TrySetResult((
                json.GetProperty("userId").GetInt32(),
                json.GetProperty("hasAudio").GetBoolean()));
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("SetMediaPermission", studentId, false, true);

        var evt = await mutedTcs.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, evt.UserId);
        Assert.False(evt.HasAudio);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.LiveSessionParticipants
            .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
        Assert.False(row.HasAudio);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P071_Teacher_mute_all_mutes_other_participants()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var s1 = await CreateStudentAsync(director);
        var s2 = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, s1);
        await EnrollAsync(director, classId, s2);
        var sessionId = await OpenSessionAsync(teacher, classId);
        var t1 = await LoginAsync(await StudentEmailAsync(director, s1), "Student#12345");
        var t2 = await LoginAsync(await StudentEmailAsync(director, s2), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await using var hub1 = BuildHub(t1);
        await using var hub2 = BuildHub(t2);

        // Grant audio first so mute-all is a real change
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // participants created on join; start hubs first
        }

        await teacherHub.StartAsync();
        await hub1.StartAsync();
        await hub2.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await hub1.InvokeAsync("JoinRoom", sessionId);
        await hub2.InvokeAsync("JoinRoom", sessionId);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var parts = await db.LiveSessionParticipants
                .Where(p => p.LiveSessionId == sessionId && p.LeftAt == null)
                .ToListAsync();
            foreach (var p in parts.Where(p => p.UserId != teacherId))
                p.SetMediaPermission(true, true, teacherId);
            await db.SaveChangesAsync();
        }

        var got = new HashSet<int>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnMute(object payload)
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (!json.GetProperty("hasAudio").GetBoolean())
            {
                got.Add(json.GetProperty("userId").GetInt32());
                if (got.Contains(s1) && got.Contains(s2))
                    done.TrySetResult();
            }
        }

        hub1.On<object>("MediaPermissionChanged", OnMute);
        hub2.On<object>("MediaPermissionChanged", OnMute);

        await teacherHub.InvokeAsync("MuteAll");
        await done.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var parts = await db.LiveSessionParticipants
                .Where(p => p.LiveSessionId == sessionId && p.LeftAt == null)
                .ToListAsync();
            Assert.All(parts.Where(p => p.UserId != teacherId), p => Assert.False(p.HasAudio));
        }

        await teacherHub.InvokeAsync("LeaveRoom");
        await hub1.InvokeAsync("LeaveRoom");
        await hub2.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P071_Student_cannot_mute_all_or_set_permission()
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
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        var muteAllEx = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("MuteAll"));
        Assert.Contains("Teacher", muteAllEx.Message, StringComparison.OrdinalIgnoreCase);

        var setEx = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("SetMediaPermission", teacherId, false, true));
        Assert.Contains("Teacher", setEx.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P071_Student_joins_with_av_allowed_asks_again_only_after_teacher_turns_it_off()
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

        var teacherState = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var studentState = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        teacherHub.On<object>("RoomState", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            teacherState.TrySetResult(json);
        });
        studentHub.On<object>("RoomState", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            studentState.TrySetResult(json);
        });

        var requested = new TaskCompletionSource<(int UserId, bool Audio, bool Video)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        teacherHub.On<object>("MediaPermissionRequested", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            requested.TrySetResult((
                json.GetProperty("userId").GetInt32(),
                json.GetProperty("audio").GetBoolean(),
                json.GetProperty("video").GetBoolean()));
        });

        var granted = new TaskCompletionSource<(int UserId, bool HasAudio, bool HasVideo)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        var teacherRoom = await teacherState.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.True(teacherRoom.GetProperty("selfHasAudio").GetBoolean());
        Assert.True(teacherRoom.GetProperty("selfHasVideo").GetBoolean());
        Assert.True(teacherRoom.GetProperty("selfIsTeacher").GetBoolean());
        Assert.Equal(teacherId, teacherRoom.GetProperty("selfUserId").GetInt32());
        Assert.Equal(teacherId, teacherRoom.GetProperty("teacherUserId").GetInt32());

        // Mic and camera are allowed from the start: no request needed.
        var studentRoom = await studentState.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.True(studentRoom.GetProperty("selfHasAudio").GetBoolean());
        Assert.True(studentRoom.GetProperty("selfHasVideo").GetBoolean());
        Assert.False(studentRoom.GetProperty("selfIsTeacher").GetBoolean());

        // The teacher turns them off; only now the student has to ask.
        var revoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("MediaPermissionChanged", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (!json.GetProperty("hasAudio").GetBoolean())
                revoked.TrySetResult();
            else
                granted.TrySetResult((
                    json.GetProperty("userId").GetInt32(),
                    json.GetProperty("hasAudio").GetBoolean(),
                    json.GetProperty("hasVideo").GetBoolean()));
        });
        await teacherHub.InvokeAsync("SetMediaPermission", studentId, false, false);
        await revoked.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await studentHub.InvokeAsync("RequestMedia", true, true);
        var req = await requested.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, req.UserId);
        Assert.True(req.Audio);
        Assert.True(req.Video);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.False(row.HasAudio);
            Assert.False(row.HasVideo);
        }

        await teacherHub.InvokeAsync("SetMediaPermission", studentId, true, true);
        var evt = await granted.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, evt.UserId);
        Assert.True(evt.HasAudio);
        Assert.True(evt.HasVideo);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.True(row.HasAudio);
            Assert.True(row.HasVideo);
        }

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P071_Rest_set_media_applies_for_teacher()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await OpenSessionAsync(teacher, classId);

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(
            await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345"));
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        using var req = AuthedJson(teacher, HttpMethod.Post,
            $"/api/LiveSessions/{sessionId}/participants/{studentId}/media",
            new { hasAudio = false, hasVideo = true });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var body = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.False(body.GetProperty("data").GetProperty("hasAudio").GetBoolean());

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P071_Student_rejoin_keeps_what_the_teacher_turned_off()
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
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("SetMediaPermission", studentId, false, true);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.True(row.HasVideo);
            Assert.False(row.HasAudio);
        }

        await studentHub.InvokeAsync("LeaveRoom");

        var rejoinState = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("RoomState", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            rejoinState.TrySetResult(json);
        });
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        // Leaving and coming back does not bypass the teacher: the mic stays off, the camera stays allowed.
        var room = await rejoinState.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.False(room.GetProperty("selfHasAudio").GetBoolean());
        Assert.True(room.GetProperty("selfHasVideo").GetBoolean());

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.False(row.HasAudio);
            Assert.True(row.HasVideo);
        }

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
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
        var email = $"mu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Mute",
    lastName = "Student",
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
            title = $"Mute {Guid.NewGuid():N}"[..14],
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

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
