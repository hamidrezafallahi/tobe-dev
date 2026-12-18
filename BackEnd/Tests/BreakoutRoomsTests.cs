using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P080 — Breakout rooms v1 (2 groups); cross-group signal blocked.</summary>
public class BreakoutRoomsTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public BreakoutRoomsTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P080_Start_assigns_two_groups_and_filters_room_state()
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
        await using var student1Hub = BuildHub(t1);
        await using var student2Hub = BuildHub(t2);

        var s1Breakout = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var s2Breakout = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var s1Room = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var s2Room = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        student1Hub.On<object>("BreakoutChanged", p =>
            s1Breakout.TrySetResult(JsonSerializer.SerializeToElement(p)));
        student2Hub.On<object>("BreakoutChanged", p =>
            s2Breakout.TrySetResult(JsonSerializer.SerializeToElement(p)));
        student1Hub.On<object>("RoomState", p =>
        {
            var json = JsonSerializer.SerializeToElement(p);
            if (json.TryGetProperty("breakoutActive", out var a) && a.GetBoolean())
                s1Room.TrySetResult(json);
        });
        student2Hub.On<object>("RoomState", p =>
        {
            var json = JsonSerializer.SerializeToElement(p);
            if (json.TryGetProperty("breakoutActive", out var a) && a.GetBoolean())
                s2Room.TrySetResult(json);
        });

        await teacherHub.StartAsync();
        await student1Hub.StartAsync();
        await student2Hub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await student1Hub.InvokeAsync("JoinRoom", sessionId);
        await student2Hub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("StartBreakout");

        var bo1 = await s1Breakout.Task.WaitAsync(TimeSpan.FromSeconds(8));
        var bo2 = await s2Breakout.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.True(bo1.GetProperty("active").GetBoolean());
        Assert.True(bo2.GetProperty("active").GetBoolean());
        Assert.Equal(2, bo1.GetProperty("groups").GetArrayLength());

        var room1 = await s1Room.Task.WaitAsync(TimeSpan.FromSeconds(8));
        var room2 = await s2Room.Task.WaitAsync(TimeSpan.FromSeconds(8));
        var g1 = room1.GetProperty("selfBreakoutGroup").GetInt32();
        var g2 = room2.GetProperty("selfBreakoutGroup").GetInt32();
        Assert.True(g1 is 1 or 2);
        Assert.True(g2 is 1 or 2);
        Assert.NotEqual(g1, g2);

        // Each student should see teacher, not the other student.
        var peers1 = room1.GetProperty("peers").EnumerateArray()
            .Select(p => p.GetProperty("userId").GetInt32()).ToHashSet();
        var peers2 = room2.GetProperty("peers").EnumerateArray()
            .Select(p => p.GetProperty("userId").GetInt32()).ToHashSet();
        Assert.Contains(teacherId, peers1);
        Assert.Contains(teacherId, peers2);
        Assert.DoesNotContain(s2, peers1);
        Assert.DoesNotContain(s1, peers2);

        await teacherHub.InvokeAsync("LeaveRoom");
        await student1Hub.InvokeAsync("LeaveRoom");
        await student2Hub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P080_Cross_group_signal_blocked_end_clears()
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
        await using var student1Hub = BuildHub(t1);
        await using var student2Hub = BuildHub(t2);

        var s1State = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var s2State = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        student1Hub.On<object>("RoomState", p =>
        {
            var json = JsonSerializer.SerializeToElement(p);
            if (json.TryGetProperty("breakoutActive", out var a) && a.GetBoolean())
                s1State.TrySetResult(json.GetProperty("selfConnectionId").GetString()!);
        });
        student2Hub.On<object>("RoomState", p =>
        {
            var json = JsonSerializer.SerializeToElement(p);
            if (json.TryGetProperty("breakoutActive", out var a) && a.GetBoolean())
                s2State.TrySetResult(json.GetProperty("selfConnectionId").GetString()!);
            else if (json.TryGetProperty("breakoutActive", out var off) && !off.GetBoolean()
                     && json.TryGetProperty("peers", out var peers)
                     && peers.EnumerateArray().Any(x => x.GetProperty("userId").GetInt32() == s1))
                ended.TrySetResult();
        });

        await teacherHub.StartAsync();
        await student1Hub.StartAsync();
        await student2Hub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await student1Hub.InvokeAsync("JoinRoom", sessionId);
        await student2Hub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("StartBreakout");

        var targetConn = await s2State.Task.WaitAsync(TimeSpan.FromSeconds(8));
        _ = await s1State.Task.WaitAsync(TimeSpan.FromSeconds(8));

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => student1Hub.InvokeAsync("SendSignal", targetConn, new { type = "offer", sdp = "x" }));
        Assert.Contains("Breakout", ex.Message, StringComparison.OrdinalIgnoreCase);

        // Teacher may still signal either student.
        await teacherHub.InvokeAsync("SendSignal", targetConn, new { type = "offer", sdp = "ok" });

        await teacherHub.InvokeAsync("EndBreakout");
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await student1Hub.InvokeAsync("SendSignal", targetConn, new { type = "offer", sdp = "after" });

        await teacherHub.InvokeAsync("LeaveRoom");
        await student1Hub.InvokeAsync("LeaveRoom");
        await student2Hub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P080_Student_cannot_start_breakout()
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
        var studentToken = await LoginAsync(await StudentEmailAsync(director, s1), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        await using var student2Hub = BuildHub(
            await LoginAsync(await StudentEmailAsync(director, s2), "Student#12345"));

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await student2Hub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await student2Hub.InvokeAsync("JoinRoom", sessionId);

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("StartBreakout"));
        Assert.Contains("Teacher", ex.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
        await student2Hub.InvokeAsync("LeaveRoom");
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
        var email = $"bo{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Breakout",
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
            title = $"BO {Guid.NewGuid():N}"[..14],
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
