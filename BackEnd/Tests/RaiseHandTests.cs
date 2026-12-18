using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P073 — Raise hand + teacher acknowledge; state sync to peers.</summary>
public class RaiseHandTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public RaiseHandTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P073_Raise_hand_syncs_and_teacher_acknowledge_lowers()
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

        var raisedOnTeacher = new TaskCompletionSource<(int UserId, bool Raised)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var loweredOnStudent = new TaskCompletionSource<(int UserId, bool Raised, bool Ack)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        teacherHub.On<object>("HandStateChanged", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (json.GetProperty("handRaised").GetBoolean())
                raisedOnTeacher.TrySetResult((
                    json.GetProperty("userId").GetInt32(),
                    true));
        });
        studentHub.On<object>("HandStateChanged", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (!json.GetProperty("handRaised").GetBoolean())
                loweredOnStudent.TrySetResult((
                    json.GetProperty("userId").GetInt32(),
                    false,
                    json.GetProperty("acknowledgedByTeacher").GetBoolean()));
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await studentHub.InvokeAsync("RaiseHand");
        var raised = await raisedOnTeacher.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, raised.UserId);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.True(row.IsHandRaised);
        }

        await teacherHub.InvokeAsync("AcknowledgeHand", studentId);
        var lowered = await loweredOnStudent.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(studentId, lowered.UserId);
        Assert.True(lowered.Ack);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.LiveSessionParticipants
                .FirstAsync(p => p.LiveSessionId == sessionId && p.UserId == studentId && p.LeftAt == null);
            Assert.False(row.IsHandRaised);
        }

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P073_Student_cannot_acknowledge_others_hand()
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
        await teacherHub.StartAsync();
        await hub1.StartAsync();
        await hub2.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await hub1.InvokeAsync("JoinRoom", sessionId);
        await hub2.InvokeAsync("JoinRoom", sessionId);
        await hub1.InvokeAsync("RaiseHand");

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => hub2.InvokeAsync("AcknowledgeHand", s1));

        await teacherHub.InvokeAsync("LeaveRoom");
        await hub1.InvokeAsync("LeaveRoom");
        await hub2.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P073_RoomState_includes_hand_raised_for_late_joiner()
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
        await teacherHub.StartAsync();
        await hub1.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await hub1.InvokeAsync("JoinRoom", sessionId);
        await hub1.InvokeAsync("RaiseHand");

        await using var hub2 = BuildHub(t2);
        var stateTcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub2.On<object>("RoomState", payload =>
        {
            stateTcs.TrySetResult(JsonSerializer.SerializeToElement(payload));
        });
        await hub2.StartAsync();
        await hub2.InvokeAsync("JoinRoom", sessionId);
        var state = await stateTcs.Task.WaitAsync(TimeSpan.FromSeconds(8));
        var peer = state.GetProperty("peers").EnumerateArray()
            .First(p => p.GetProperty("userId").GetInt32() == s1);
        Assert.True(peer.GetProperty("handRaised").GetBoolean());

        await teacherHub.InvokeAsync("LeaveRoom");
        await hub1.InvokeAsync("LeaveRoom");
        await hub2.InvokeAsync("LeaveRoom");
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
        var email = $"rh{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Hand",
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
            title = $"Hand {Guid.NewGuid():N}"[..14],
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
