using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P075 — Whiteboard sync with seq/snapshot + teacher clear.</summary>
public class WhiteboardSyncTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public WhiteboardSyncTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P075_Stroke_syncs_to_peer_with_seq()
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
        var strokeOnStudent = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        studentHub.On<object>("WhiteboardOps", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (json.TryGetProperty("type", out var t)
                && t.GetString() == "stroke")
                strokeOnStudent.TrySetResult(json);
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("BroadcastWhiteboard", new
        {
            type = "stroke",
            from = new { x = 10, y = 20 },
            to = new { x = 30, y = 40 }
        });

        var op = await strokeOnStudent.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("stroke", op.GetProperty("type").GetString());
        Assert.True(op.TryGetProperty("seq", out var seq));
        Assert.True(seq.GetInt64() > 0);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P075_Teacher_clear_resets_and_student_cannot_clear()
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
        var clearOnStudent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        studentHub.On<object>("WhiteboardOps", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            if (json.TryGetProperty("type", out var t) && t.GetString() == "clear")
                clearOnStudent.TrySetResult();
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("ClearWhiteboard"));
        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("BroadcastWhiteboard", new { type = "clear" }));

        await teacherHub.InvokeAsync("ClearWhiteboard");
        await clearOnStudent.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P075_Late_joiner_receives_whiteboard_snapshot()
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
        await teacherHub.InvokeAsync("BroadcastWhiteboard", new
        {
            type = "stroke",
            from = new { x = 1, y = 2 },
            to = new { x = 3, y = 4 }
        });
        await teacherHub.InvokeAsync("BroadcastWhiteboard", new
        {
            type = "text",
            data = "hello-board"
        });

        await using var studentHub = BuildHub(studentToken);
        var snapshot = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("WhiteboardState", payload =>
        {
            snapshot.TrySetResult(JsonSerializer.SerializeToElement(payload));
        });

        await studentHub.StartAsync();
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        var state = await snapshot.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.True(state.GetProperty("seq").GetInt64() >= 2);
        Assert.Equal("hello-board", state.GetProperty("text").GetString());
        Assert.True(state.GetProperty("strokes").GetArrayLength() >= 1);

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
        var email = $"wb{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Whiteboard",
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
            title = $"Board {Guid.NewGuid():N}"[..14],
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
