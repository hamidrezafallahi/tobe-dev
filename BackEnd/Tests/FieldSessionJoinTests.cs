using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// P083 — internal field proxy: 20 live sessions with Join success report + ICE checklist gate.
/// </summary>
public class FieldSessionJoinTests : IClassFixture<InstituteApiFactory>
{
    private const int SessionCount = 20;

    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public FieldSessionJoinTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P083_Twenty_internal_sessions_join_success_report()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        // Network checklist item: ICE must expose STUN + TURN before session loop.
        await AssertIceServersAsync(teacher);

        var occurrenceIds = await TestOccurrenceHelper.CreateOccurrenceBatchAsync(
            _client, teacher, classId, SessionCount);

        var attempted = 0;
        var succeeded = 0;
        var failures = new List<string>();

        for (var i = 0; i < SessionCount; i++)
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
                failures.Add($"session#{i + 1} id={sessionId}: {ex.GetType().Name}: {ex.Message}");
                if (sessionId > 0)
                {
                    try
                    {
                        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
                        await _client.SendAsync(close);
                    }
                    catch
                    {
                        /* best effort */
                    }
                }
            }
        }

        var rate = attempted == 0 ? 0 : (double)succeeded / attempted * 100.0;
        var report = new
        {
            phase = "P083",
            sessionAttempts = attempted,
            joinSuccesses = succeeded,
            joinSuccessRatePercent = Math.Round(rate, 2),
            failures
        };

        // Emit machine-readable report line for ops logs / CI.
        Console.WriteLine("P083_JOIN_SUCCESS_REPORT " + JsonSerializer.Serialize(report));

        Assert.Equal(SessionCount, attempted);
        Assert.Empty(failures);
        Assert.Equal(SessionCount, succeeded);
        Assert.True(rate >= 100.0, $"Join success rate {rate}% below 100% for internal field proxy.");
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

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"f83{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Field",
    lastName = "P083 Student",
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
            title = $"F83 {Guid.NewGuid():N}"[..14],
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
