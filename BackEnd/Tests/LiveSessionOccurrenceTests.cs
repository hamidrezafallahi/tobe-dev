using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P079 — LiveSession open requires Occurrence; no orphan rooms.</summary>
public class LiveSessionOccurrenceTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public LiveSessionOccurrenceTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P079_Open_requires_occurrence_id()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var missing = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open", new { classId });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(missing)).StatusCode);

        using var zero = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open",
            new { classId, occurrenceId = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(zero)).StatusCode);
    }

    [Fact]
    public async Task P079_Open_attaches_occurrence_and_returns_occurrence_id()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var occurrenceId = await TestOccurrenceHelper.CreateOccurrenceAsync(_client, teacher, classId);

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open",
            new { classId, occurrenceId });
        var openRes = await _client.SendAsync(open);
        openRes.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var sessionId = data.GetProperty("id").GetInt32();
        Assert.Equal(occurrenceId, data.GetProperty("occurrenceId").GetInt32());

        var from = DateTime.UtcNow.Date.AddDays(-1).ToString("o");
        var to = DateTime.UtcNow.Date.AddDays(40).ToString("o");
        var list = await GetJsonAsync(director,
            $"/api/Occurrences?classId={classId}&fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}");
        var row = list.GetProperty("data").EnumerateArray()
            .Single(o => o.GetProperty("id").GetInt32() == occurrenceId);
        Assert.Equal(sessionId, row.GetProperty("liveSessionId").GetInt32());
    }

    [Fact]
    public async Task P079_Rejects_double_link_and_wrong_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var otherClassId = await CreateClassAsync(director, teacherId);
        var occurrenceId = await TestOccurrenceHelper.CreateOccurrenceAsync(_client, teacher, classId);
        var otherOcc = await TestOccurrenceHelper.CreateOccurrenceAsync(_client, teacher, otherClassId);

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open",
            new { classId, occurrenceId });
        var openRes = await _client.SendAsync(open);
        openRes.EnsureSuccessStatusCode();
        var sessionId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        using var relink = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open",
            new { classId, occurrenceId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(relink)).StatusCode);

        using var wrong = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open",
            new { classId, occurrenceId = otherOcc });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(wrong)).StatusCode);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"OccBind {Guid.NewGuid():N}"[..16],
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
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
