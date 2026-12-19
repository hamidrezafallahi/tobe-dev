using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P072 — Teacher kick + LockJoin; kicked user cannot return until unlock.</summary>
public class KickLockTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public KickLockTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P072_Kicked_student_cannot_rejoin_until_unlock()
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
        var kicked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("Kicked", _ => kicked.TrySetResult());

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("Kick", studentId);
        await kicked.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId);
            Assert.True(row.IsKicked);
            Assert.NotNull(row.LeftAt);
        }

        // New hub attempt while kicked — must fail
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
    public async Task P072_LockJoin_blocks_new_student_until_unlock()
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
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("SetLockJoin", true);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.LiveSessions.FirstAsync(s => s.Id == sessionId);
            Assert.True(session.LockJoin);
        }

        await using var studentHub = BuildHub(studentToken);
        await studentHub.StartAsync();
        var lockEx = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("JoinRoom", sessionId));
        Assert.Contains("locked", lockEx.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("UnlockJoin");
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P072_Student_cannot_kick_or_lock()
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

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("Kick", teacherId));
        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("SetLockJoin", true));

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
        var email = $"kk{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Kick",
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
            title = $"Kick {Guid.NewGuid():N}"[..14],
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
