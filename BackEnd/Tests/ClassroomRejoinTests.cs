using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Leaving a live class (button, tab close or reload) must never block coming back in.</summary>
public class ClassroomRejoinTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public ClassroomRejoinTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public enum ExitKind { LeaveButton, CloseTab, ReloadBeforeDisconnect }

    [Theory]
    [InlineData(true, ExitKind.LeaveButton)]
    [InlineData(true, ExitKind.CloseTab)]
    [InlineData(true, ExitKind.ReloadBeforeDisconnect)]
    [InlineData(false, ExitKind.LeaveButton)]
    [InlineData(false, ExitKind.CloseTab)]
    [InlineData(false, ExitKind.ReloadBeforeDisconnect)]
    public async Task Participant_can_rejoin_after_leaving(bool teacherLeaves, ExitKind exit)
    {
        var (teacher, student, sessionId) = await ArrangeSessionAsync();

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        await JoinAsync(teacherHub, sessionId);
        await JoinAsync(studentHub, sessionId);

        var leaver = teacherLeaves ? teacherHub : studentHub;
        var stayer = teacherLeaves ? studentHub : teacherHub;
        var token = teacherLeaves ? teacher : student;

        var rejoinSeen = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        stayer.On<JsonElement>("UserJoined", _ => rejoinSeen.TrySetResult(true));

        await using var again = BuildHub(token);
        switch (exit)
        {
            case ExitKind.LeaveButton:
                await leaver.InvokeAsync("LeaveRoom");
                await leaver.StopAsync();
                break;
            case ExitKind.CloseTab:
                await leaver.StopAsync();
                break;
        }

        var state = await JoinAsync(again, sessionId);
        if (exit == ExitKind.ReloadBeforeDisconnect)
            await leaver.StopAsync();

        Assert.False(state.GetProperty("awaitingAdmission").GetBoolean(), state.ToString());
        await rejoinSeen.Task.WaitAsync(TimeSpan.FromSeconds(8));

        var lobby = await GetJsonAsync(token, $"/api/LiveSessions/{sessionId}/lobby");
        var inside = lobby.GetProperty("data").GetProperty("inside").EnumerateArray().Count();
        Assert.Equal(2, inside);
    }

    private async Task<(string Teacher, string Student, int SessionId)> ArrangeSessionAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = (await GetJsonAsync(director, "/api/Users?role=Teacher"))
            .GetProperty("data")[0].GetProperty("id").GetInt32();

        var termId = (await GetJsonAsync(director, "/api/Terms")).GetProperty("data")[0].GetProperty("id").GetInt32();
        var classId = await PostForIdAsync(director, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"RJ {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });

        var email = $"rj{Guid.NewGuid():N}"[..12] + "@institute.local";
        var studentId = await PostForIdAsync(director, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Rejoin",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        using (var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId }))
            (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        var student = await LoginAsync(email, "Student#12345");

        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        return (teacher, student, sessionId);
    }

    private static async Task<JsonElement> JoinAsync(HubConnection hub, int sessionId)
    {
        var state = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sub = hub.On<JsonElement>("RoomState", s => state.TrySetResult(s));
        if (hub.State == HubConnectionState.Disconnected)
            await hub.StartAsync();
        await hub.InvokeAsync("JoinRoom", sessionId);
        return await state.Task.WaitAsync(TimeSpan.FromSeconds(8));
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

    private async Task<int> PostForIdAsync(string token, string url, object body)
    {
        using var req = AuthedJson(token, HttpMethod.Post, url, body);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
