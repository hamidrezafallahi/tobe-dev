using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class CalendarOccurrenceTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CalendarOccurrenceTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P022_Teacher_mine_returns_generated_occurrences()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var targetDow = DateTime.UtcNow.DayOfWeek;
        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)targetDow,
            startTime = "09:00:00",
            endTime = "10:00:00",
            roomOrOnlineNote = "Online"
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new
        {
            classId,
            weeksAhead = 4
        });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();

        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var from = DateTime.UtcNow.Date.ToString("o");
        var to = DateTime.UtcNow.Date.AddDays(28).ToString("o");
        var mine = await GetJsonAsync(teacher, $"/api/Occurrences/mine?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}");
        Assert.True(mine.GetProperty("isSuccess").GetBoolean());
        var items = mine.GetProperty("data").EnumerateArray()
            .Where(o => o.GetProperty("classId").GetInt32() == classId)
            .ToList();
        Assert.True(items.Count >= 1);
        Assert.False(string.IsNullOrWhiteSpace(items[0].GetProperty("classTitle").GetString()));
    }

    [Fact]
    public async Task P022_Mine_requires_auth()
    {
        var res = await _client.GetAsync("/api/Occurrences/mine");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Cal {Guid.NewGuid():N}"[..14],
            level = "A2",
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
