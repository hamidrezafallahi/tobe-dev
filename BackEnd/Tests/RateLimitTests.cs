using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Features.LiveSessions;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class RateLimitApiFactory : InstituteApiFactory
{
    protected override IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?>
        {
            ["RateLimiting:ForceInTests"] = "true",
            ["RateLimiting:Enabled"] = "true",
            ["RateLimiting:AuthPermitLimit"] = "5",
            ["RateLimiting:AuthWindowSeconds"] = "60",
            ["RateLimiting:UploadPermitLimit"] = "5",
            ["RateLimiting:UploadWindowSeconds"] = "60"
        };
}

/// <summary>P093 — rate limit auth/chat/upload at API (+ nginx edge config). Defensive 429 checks.</summary>
public class RateLimitTests : IClassFixture<RateLimitApiFactory>
{
    private readonly RateLimitApiFactory _factory;
    private readonly HttpClient _client;

    public RateLimitTests(RateLimitApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P093_Auth_login_flood_returns_429()
    {
        var ip = NewClientIp();
        HttpStatusCode last = 0;
        for (var i = 0; i < 6; i++)
        {
            last = await LoginStatusAsync("nobody@institute.local", "wrong-password", ip);
            if (i < 5)
                Assert.Equal(HttpStatusCode.Unauthorized, last);
        }

        Assert.Equal((HttpStatusCode)429, last);
    }

    [Fact]
    public async Task P093_Upload_submit_flood_returns_429()
    {
        var ip = NewClientIp();
        var student = await LoginAsync("student@institute.local", "ChangeMe!123", ip);
        var director = await LoginAsync("director@institute.local", "ChangeMe!123", ip);
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123", ip);
        var teacherId = await FindUserIdAsync(director, "Teacher", ip);
        var studentId = await FindUserIdAsync(director, "Student", ip);
        var classId = await CreateClassAsync(director, teacherId, ip);
        await EnrollAsync(director, classId, studentId, ip);
        var assignmentId = await CreateAssignmentAsync(teacher, classId, ip);

        HttpStatusCode last = 0;
        for (var i = 0; i < 6; i++)
        {
            using var submit = AuthedJson(
                student,
                HttpMethod.Post,
                $"/api/Assignments/{assignmentId}/submission/submit",
                new { bodyText = $"attempt-{i}" },
                ip);
            last = (await _client.SendAsync(submit)).StatusCode;
        }

        Assert.Equal((HttpStatusCode)429, last);
    }

    [Fact]
    public async Task P093_Chat_spam_still_rate_limited()
    {
        ChatRateLimiter.Reset();
        var ip = NewClientIp();
        var director = await LoginAsync("director@institute.local", "ChangeMe!123", ip);
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123", ip);
        var student = await LoginAsync("student@institute.local", "ChangeMe!123", ip);
        var teacherId = await FindUserIdAsync(director, "Teacher", ip);
        var studentId = await FindUserIdAsync(director, "Student", ip);
        var classId = await CreateClassAsync(director, teacherId, ip);
        await EnrollAsync(director, classId, studentId, ip);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        for (var i = 0; i < 5; i++)
            await studentHub.InvokeAsync("SendChat", $"p093-{i}");

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("SendChat", "spam"));
        Assert.Contains("Too many", ex.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public void P093_Nginx_edge_has_identity_upload_and_429()
    {
        var nginx = File.ReadAllText(FindRepoFile("docker/nginx/nginx.conf"));
        Assert.Contains("zone=identity", nginx);
        Assert.Contains("zone=upload", nginx);
        Assert.Contains("rate=1r/s", nginx);
        Assert.Contains("limit_req_status 429", nginx);

        var site = File.ReadAllText(FindRepoFile("docker/nginx/conf.d/default.conf"));
        Assert.Contains("/api/Identity/", site);
        Assert.Contains("zone=identity", site);
        Assert.Contains("/api/Assignments/", site);
        Assert.Contains("zone=upload", site);
        Assert.Contains("P077", site);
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

    private async Task<string> LoginAsync(string email, string password, string ip)
    {
        using var req = Json("POST", "/api/Identity/login", new { email, password }, ip);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpStatusCode> LoginStatusAsync(string email, string password, string ip)
    {
        using var req = Json("POST", "/api/Identity/login", new { email, password }, ip);
        return (await _client.SendAsync(req)).StatusCode;
    }

    private async Task<int> FindUserIdAsync(string token, string role, string ip)
    {
        using var req = Authed(token, HttpMethod.Get, $"/api/Users?role={role}", ip);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data")[0].GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, string ip)
    {
        using var termsReq = Authed(token, HttpMethod.Get, "/api/Terms", ip);
        var termsRes = await _client.SendAsync(termsReq);
        termsRes.EnsureSuccessStatusCode();
        var termId = JsonDocument.Parse(await termsRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"RL {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        }, ip);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId, string ip)
    {
        using var enroll = AuthedJson(
            token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId }, ip);
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId, string ip)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P093 upload",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = true,
            moduleId = (int?)null
        }, ip);
        var res = await _client.SendAsync(create);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private static HttpRequestMessage Json(string method, string url, object body, string ip)
    {
        var req = new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        return req;
    }

    private static HttpRequestMessage Authed(string token, HttpMethod method, string url, string ip)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        return req;
    }

    private static HttpRequestMessage AuthedJson(
        string token, HttpMethod method, string url, object body, string ip)
    {
        var req = Authed(token, method, url, ip);
        req.Content = JsonContent.Create(body);
        return req;
    }

    private static string NewClientIp()
        => $"198.51.100.{Random.Shared.Next(1, 254)}";

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
                return candidate;
            if (File.Exists(Path.Combine(dir.FullName, "ROADMAP.md")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
    }
}
