using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P012 Gate A ops — automated sign-off (5 concurrent joins + TURN config).</summary>
public class GateAOpsTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public GateAOpsTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P012_Ice_servers_includes_stun_and_turn()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/ice-servers");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();

        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean());
        var servers = json.GetProperty("data").GetProperty("iceServers").EnumerateArray().ToList();
        Assert.NotEmpty(servers);
        Assert.Contains(servers, s => s.GetProperty("urls").GetString()!.StartsWith("stun:", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(servers, s => s.GetProperty("urls").GetString()!.StartsWith("turn:", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task P012_Five_users_concurrent_join_classroom_hub()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var studentIds = new List<int>();
        for (var i = 0; i < 3; i++)
            studentIds.Add(await CreateStudentAsync(director));

        var seedStudentId = await FindUserIdAsync(director, "Student");
        await EnrollAsync(director, classId, seedStudentId);
        foreach (var id in studentIds)
            await EnrollAsync(director, classId, id);

        var sessionId = await OpenSessionAsync(teacher, classId);

        var tokens = new[]
        {
            teacher,
            director,
            await LoginAsync("student@institute.local", "ChangeMe!123"),
            await LoginAsync(await StudentEmailAsync(director, studentIds[0]), "Student#12345"),
            await LoginAsync(await StudentEmailAsync(director, studentIds[1]), "Student#12345"),
        };

        var connections = new List<HubConnection>();
        var peerCounts = new List<int>();

        foreach (var token in tokens)
        {
            var conn = BuildHubConnection(token);
            var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            conn.On<JsonElement>("RoomState", state =>
            {
                tcs.TrySetResult(state.GetProperty("peers").GetArrayLength());
            });
            await conn.StartAsync();
            await conn.InvokeAsync("JoinRoom", sessionId);
            peerCounts.Add(await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            connections.Add(conn);
            await Task.Delay(150);
        }

        Assert.Equal(5, peerCounts.Count);
        Assert.Equal(4, peerCounts[^1]);
        Assert.Equal(0, peerCounts[0]);

        foreach (var conn in connections)
        {
            try { await conn.InvokeAsync("LeaveRoom"); } catch { /* best effort */ }
            await conn.DisposeAsync();
        }
    }

    private HubConnection BuildHubConnection(string token)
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

    private async Task<int> OpenSessionAsync(string teacherToken, int classId)
    {
        using var req = AuthedJson(teacherToken, HttpMethod.Post, "/api/LiveSessions/open", new { classId });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"ga{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            email,
            fullName = "Gate A Student",
            password = "Student#12345",
            role = "Student"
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
        {
            title = $"GateA {Guid.NewGuid():N}"[..14],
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
