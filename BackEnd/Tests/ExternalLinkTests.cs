using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ExternalLinkTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ExternalLinkTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P049_Teacher_adds_titled_url_student_sees_it_on_path()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        var moduleId = await CreateModuleAsync(teacher, classId, "Week 1");
        using var publish = AuthedJson(teacher, HttpMethod.Put, $"/api/Modules/{moduleId}", new
        {
            title = "Week 1",
            isPublished = true
        });
        (await _client.SendAsync(publish)).EnsureSuccessStatusCode();

        using var add = AuthedJson(teacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/external", new
        {
            title = "BBC Learning English",
            url = "https://www.bbc.co.uk/learningenglish"
        });
        var addRes = await _client.SendAsync(add);
        Assert.Equal(HttpStatusCode.OK, addRes.StatusCode);
        var created = JsonDocument.Parse(await addRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(2, created.GetProperty("contentType").GetInt32());
        Assert.Equal("BBC Learning English", created.GetProperty("title").GetString());
        Assert.Equal("https://www.bbc.co.uk/learningenglish", created.GetProperty("externalUrl").GetString());

        var path = await GetJsonAsync(student, $"/api/Modules/learning-path?classId={classId}");
        var items = path.GetProperty("data")[0].GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal(2, items[0].GetProperty("contentType").GetInt32());
        Assert.Equal("BBC Learning English", items[0].GetProperty("title").GetString());
        Assert.Equal("https://www.bbc.co.uk/learningenglish", items[0].GetProperty("externalUrl").GetString());
    }

    [Fact]
    public async Task P049_Non_http_url_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var moduleId = await CreateModuleAsync(teacher, classId, "Week 1");

        using var js = AuthedJson(teacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/external", new
        {
            title = "Bad",
            url = "javascript:alert(1)"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(js)).StatusCode);

        using var relative = AuthedJson(teacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/external", new
        {
            title = "Relative",
            url = "/internal/path"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(relative)).StatusCode);
    }

    [Fact]
    public async Task P049_Other_teacher_cannot_add_external_link()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var moduleId = await CreateModuleAsync(teacher, classId, "Week 1");

        var otherEmail = $"tch{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var createUser = AuthedJson(director, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email = otherEmail,
    firstName = "Other",
    lastName = "Teacher",
    password = "Teacher#12345",
    role = "Teacher",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        (await _client.SendAsync(createUser)).EnsureSuccessStatusCode();
        var otherTeacher = await LoginAsync(otherEmail, "Teacher#12345");

        using var add = AuthedJson(otherTeacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/external", new
        {
            title = "Should fail",
            url = "https://example.com/lesson"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(add)).StatusCode);
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateModuleAsync(string token, int classId, string title)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Modules", new { classId, title });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Ext {Guid.NewGuid():N}"[..14],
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
