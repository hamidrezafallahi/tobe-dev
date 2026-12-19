using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ClassModuleTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ClassModuleTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P033_Student_cannot_create_module()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = AuthedJson(student, HttpMethod.Post, "/api/Modules", new
        {
            classId,
            title = "Week 1"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P033_Teacher_creates_updates_and_lists_modules()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Modules", new
        {
            classId,
            title = "Unit 1 — Introduction"
        });
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var moduleId = created.GetProperty("id").GetInt32();
        Assert.Equal(1, created.GetProperty("sortOrder").GetInt32());
        Assert.False(created.GetProperty("isPublished").GetBoolean());

        using var update = AuthedJson(teacher, HttpMethod.Put, $"/api/Modules/{moduleId}", new
        {
            title = "Unit 1 — Updated",
            isPublished = true
        });
        (await _client.SendAsync(update)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(teacher, $"/api/Modules?classId={classId}");
        var items = list.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal("Unit 1 — Updated", items[0].GetProperty("title").GetString());
        Assert.True(items[0].GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task P033_Reorder_modules_updates_sort_order()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var idA = await CreateModuleAsync(teacher, classId, "A");
        var idB = await CreateModuleAsync(teacher, classId, "B");
        var idC = await CreateModuleAsync(teacher, classId, "C");

        using var reorder = AuthedJson(teacher, HttpMethod.Put, "/api/Modules/reorder", new
        {
            classId,
            moduleIds = new[] { idC, idA, idB }
        });
        (await _client.SendAsync(reorder)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(teacher, $"/api/Modules?classId={classId}");
        var titles = list.GetProperty("data").EnumerateArray()
            .Select(m => m.GetProperty("title").GetString())
            .ToList();
        Assert.Equal(["C", "A", "B"], titles);
    }

    [Fact]
    public async Task P033_Other_teacher_cannot_manage_modules()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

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

        using var create = AuthedJson(otherTeacher, HttpMethod.Post, "/api/Modules", new
        {
            classId,
            title = "Intrusion"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(create)).StatusCode);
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
            title = $"Mod {Guid.NewGuid():N}"[..14],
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
