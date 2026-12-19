using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P081 — Recording metadata (start/end/path) with Available/Failed flags.</summary>
public class RecordingMetadataTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public RecordingMetadataTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Recording_pages_keep_class_totals_and_return_newest_first()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await OpenSessionAsync(teacher, classId);
        int[] expected;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var recordings = Enumerable.Range(1, 3).Select(index =>
            {
                var recording = LanguageInstitute.Domain.Entities.SessionRecording.Start(sessionId, teacherId, "video/webm", $"paging-{index}.webm");
                recording.Finish(128, 1);
                return recording;
            }).ToArray();
            db.SessionRecordings.AddRange(recordings);
            await db.SaveChangesAsync();
            expected = recordings.Reverse().Select(row => row.Id).ToArray();
        }

        var first = (await GetJsonAsync(teacher, $"/api/Recordings?classId={classId}&page=1&pageSize=2")).GetProperty("data");
        var second = (await GetJsonAsync(teacher, $"/api/Recordings?classId={classId}&page=2&pageSize=2")).GetProperty("data");
        Assert.Equal(3, first.GetProperty("totalCount").GetInt32());
        Assert.Contains(first.GetProperty("classes").EnumerateArray(), row =>
            row.GetProperty("id").GetInt32() == classId && row.GetProperty("count").GetInt32() == 3);
        Assert.Equal(expected, first.GetProperty("records").EnumerateArray()
            .Concat(second.GetProperty("records").EnumerateArray()).Select(row => row.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task P081_Start_then_stop_marks_Available_with_path()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await OpenSessionAsync(teacher, classId);

        using var start = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recording/start", null);
        var startRes = await _client.SendAsync(start);
        startRes.EnsureSuccessStatusCode();
        var startBody = JsonDocument.Parse(await startRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Pending", startBody.GetProperty("recordingStatus").GetString());
        Assert.True(startBody.TryGetProperty("recordingStartedAt", out var started) && started.ValueKind != JsonValueKind.Null);

        using var stop = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recording/stop",
            new { failed = false, path = $"recordings/{sessionId}/demo.meta" });
        var stopRes = await _client.SendAsync(stop);
        stopRes.EnsureSuccessStatusCode();
        var stopBody = JsonDocument.Parse(await stopRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Available", stopBody.GetProperty("recordingStatus").GetString());
        Assert.Equal($"recordings/{sessionId}/demo.meta", stopBody.GetProperty("recordingPath").GetString());
        Assert.True(stopBody.TryGetProperty("recordingEndedAt", out var ended) && ended.ValueKind != JsonValueKind.Null);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.LiveSessions.FirstAsync(s => s.Id == sessionId);
        Assert.Equal(LanguageInstitute.Domain.Enums.RecordingStatus.Available, row.RecordingStatus);
        Assert.Equal($"recordings/{sessionId}/demo.meta", row.RecordingPath);
    }

    [Fact]
    public async Task P081_Stop_failed_sets_Failed_flag()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await OpenSessionAsync(teacher, classId);

        using var start = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recording/start", null);
        (await _client.SendAsync(start)).EnsureSuccessStatusCode();

        using var stop = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recording/stop",
            new { failed = true, failureReason = "disk full" });
        var stopRes = await _client.SendAsync(stop);
        stopRes.EnsureSuccessStatusCode();
        var body = JsonDocument.Parse(await stopRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Failed", body.GetProperty("recordingStatus").GetString());
        Assert.Equal("disk full", body.GetProperty("recordingFailureReason").GetString());
        Assert.True(
            !body.TryGetProperty("recordingPath", out var path)
            || path.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined);
    }

    [Fact]
    public async Task P081_Close_while_Pending_becomes_Failed_and_hub_broadcasts()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await OpenSessionAsync(teacher, classId);

        await using var hub = BuildHub(teacher);
        var changed = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<object>("RecordingChanged", p =>
            changed.TrySetResult(JsonSerializer.SerializeToElement(p)));

        await hub.StartAsync();
        await hub.InvokeAsync("JoinRoom", sessionId);
        await hub.InvokeAsync("StartRecording");
        var pending = await changed.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("Pending", pending.GetProperty("recordingStatus").GetString());

        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.LiveSessions.FirstAsync(s => s.Id == sessionId);
        Assert.Equal(LanguageInstitute.Domain.Enums.RecordingStatus.Failed, row.RecordingStatus);
        Assert.Contains("closed", row.RecordingFailureReason ?? "", StringComparison.OrdinalIgnoreCase);

        await hub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P081_Student_cannot_start_recording()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await OpenSessionAsync(teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        using var start = AuthedJson(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recording/start", null);
        var res = await _client.SendAsync(start);
        Assert.True(
            res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest,
            res.StatusCode.ToString());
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
        var email = $"rc{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Rec",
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
            title = $"Rec {Guid.NewGuid():N}"[..14],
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
