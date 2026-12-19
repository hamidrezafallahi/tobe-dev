using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ClassTermTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ClassTermTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P014_Existing_classes_have_a_term()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var json = await GetJsonAsync(director, "/api/Classes");
        Assert.True(json.GetProperty("data").GetArrayLength() > 0);
        foreach (var cls in json.GetProperty("data").EnumerateArray())
        {
            Assert.True(cls.GetProperty("termId").GetInt32() > 0);
            Assert.False(string.IsNullOrWhiteSpace(cls.GetProperty("termName").GetString()));
        }
    }

    [Fact]
    public async Task P014_Create_class_requires_term()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Classes")
        {
            Content = JsonContent.Create(new
            {
                title = "No term class",
                level = "B1",
                termId = 0,
                capacity = 10
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task P014_Cannot_enroll_when_term_is_closed()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var code = $"C{Guid.NewGuid():N}"[..10];
        using var createTerm = AuthedJson(director, HttpMethod.Post, "/api/Terms", new
        {
            name = "Closed window",
            code,
            startDate = "2026-01-01",
            endDate = "2026-06-01"
        });
        var termRes = await _client.SendAsync(createTerm);
        termRes.EnsureSuccessStatusCode();
        var termId = JsonDocument.Parse(await termRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createClass = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = "Closed-term class",
            level = "A2",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var classRes = await _client.SendAsync(createClass);
        classRes.EnsureSuccessStatusCode();
        var classId = JsonDocument.Parse(await classRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var close = new HttpRequestMessage(HttpMethod.Post, $"/api/Terms/{termId}/close");
        close.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        var studentId = await FindUserIdAsync(director, "Student");
        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId });
        var enrollRes = await _client.SendAsync(enroll);
        Assert.Equal(HttpStatusCode.Conflict, enrollRes.StatusCode);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<int> FindUserIdAsync(string token, string role)
    {
        var json = await GetJsonAsync(token, $"/api/Users?role={role}");
        return json.GetProperty("data")[0].GetProperty("id").GetInt32();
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
