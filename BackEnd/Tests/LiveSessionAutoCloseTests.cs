using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Application.Features.LiveSessions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Ended classes (time over, or closed by the teacher) must not show as open anywhere.</summary>
public class LiveSessionAutoCloseTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public LiveSessionAutoCloseTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Sweep_keeps_room_open_during_grace_and_closes_it_after()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var classId = await CreateClassAsync(director, await FindUserIdAsync(director, "Teacher"));
        var (sessionId, occurrenceId) = await TestOccurrenceHelper.OpenLiveSessionWithOccurrenceAsync(_client, teacher, classId);
        var endsAt = AsUtc((await OccurrenceRowAsync(teacher, occurrenceId)).GetProperty("endsAtUtc").GetDateTime());

        var overtime = await SweepAsync(endsAt + LiveSessionAutoClose.Grace - TimeSpan.FromMinutes(1));
        Assert.DoesNotContain(overtime, s => s.Id == sessionId);
        Assert.True(await ClassIsLiveAsync(teacher, classId));
        Assert.True((await OccurrenceRowAsync(teacher, occurrenceId)).GetProperty("isLive").GetBoolean());

        var after = await SweepAsync(endsAt + LiveSessionAutoClose.Grace + TimeSpan.FromMinutes(1));
        Assert.Contains(after, s => s.Id == sessionId);

        using var join = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join", new { });
        Assert.False((await _client.SendAsync(join)).IsSuccessStatusCode);
        Assert.False(await ClassIsLiveAsync(teacher, classId));
        var row = await OccurrenceRowAsync(teacher, occurrenceId);
        Assert.False(row.GetProperty("isLive").GetBoolean());
        var active = await GetJsonAsync(director, "/api/LiveSessions/active");
        Assert.DoesNotContain(active.GetProperty("data").EnumerateArray(), s => s.GetProperty("id").GetInt32() == sessionId);
    }

    [Fact]
    public async Task Teacher_closed_session_is_not_live_on_its_occurrence()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var classId = await CreateClassAsync(director, await FindUserIdAsync(director, "Teacher"));
        var (sessionId, occurrenceId) = await TestOccurrenceHelper.OpenLiveSessionWithOccurrenceAsync(_client, teacher, classId);

        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        var row = await OccurrenceRowAsync(teacher, occurrenceId);
        // The link is kept for history (attendance, recordings) but the class is no longer open.
        Assert.Equal(sessionId, row.GetProperty("liveSessionId").GetInt32());
        Assert.False(row.GetProperty("isLive").GetBoolean());
        Assert.False(await ClassIsLiveAsync(teacher, classId));
    }

    // SQLite hands the UTC value back without a "Z"; it is UTC regardless.
    private static DateTime AsUtc(DateTime d) => d.Kind == DateTimeKind.Local ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private async Task<List<LiveSessionAutoClose.ClosedSession>> SweepAsync(DateTime nowUtc)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await LiveSessionAutoClose.ApplyAsync(db, nowUtc);
    }

    private async Task<bool> ClassIsLiveAsync(string token, int classId)
    {
        var mine = await GetJsonAsync(token, "/api/Classes/mine");
        return mine.GetProperty("data").EnumerateArray()
            .Single(c => c.GetProperty("id").GetInt32() == classId)
            .GetProperty("isLive").GetBoolean();
    }

    private async Task<JsonElement> OccurrenceRowAsync(string token, int occurrenceId)
    {
        var from = DateTime.UtcNow.Date.AddDays(-1).ToString("o");
        var to = DateTime.UtcNow.Date.AddDays(100).ToString("o");
        var list = await GetJsonAsync(token,
            $"/api/Occurrences/mine?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}");
        return list.GetProperty("data").EnumerateArray().Single(o => o.GetProperty("id").GetInt32() == occurrenceId);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"AutoClose {Guid.NewGuid():N}"[..18],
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
