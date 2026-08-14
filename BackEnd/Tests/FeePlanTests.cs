using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class FeePlanTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public FeePlanTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P053_Staff_defines_amount_with_class_course_term_resolution()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var (courseId, classId, termId) = await SeedCourseClassAsync(director, teacherId);

        using var putDefault = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            courseId,
            title = "Default tuition",
            amount = 1_000_000
        });
        (await _client.SendAsync(putDefault)).EnsureSuccessStatusCode();

        var inheritedDefault = await GetJsonAsync(director, $"/api/FeePlans/resolve?classId={classId}");
        var defaultData = inheritedDefault.GetProperty("data");
        Assert.True(defaultData.GetProperty("exists").GetBoolean());
        Assert.Equal(1_000_000, defaultData.GetProperty("amount").GetDecimal());
        Assert.Equal("Course", defaultData.GetProperty("source").GetString());
        Assert.Equal("IRR", defaultData.GetProperty("currency").GetString());

        using var putTerm = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            courseId,
            termId,
            title = "Term tuition",
            amount = 2_000_000
        });
        (await _client.SendAsync(putTerm)).EnsureSuccessStatusCode();

        var inheritedTerm = await GetJsonAsync(director, $"/api/FeePlans/resolve?classId={classId}");
        var termData = inheritedTerm.GetProperty("data");
        Assert.Equal(2_000_000, termData.GetProperty("amount").GetDecimal());
        Assert.Equal("CourseTerm", termData.GetProperty("source").GetString());

        using var putClass = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Class tuition",
            amount = 3_000_000
        });
        var classRes = await _client.SendAsync(putClass);
        classRes.EnsureSuccessStatusCode();
        var saved = JsonDocument.Parse(await classRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Class", saved.GetProperty("scope").GetString());
        Assert.Equal(termId, saved.GetProperty("termId").GetInt32());

        var overridden = await GetJsonAsync(director, $"/api/FeePlans/resolve?classId={classId}");
        var classData = overridden.GetProperty("data");
        Assert.Equal(3_000_000, classData.GetProperty("amount").GetDecimal());
        Assert.Equal("Class", classData.GetProperty("source").GetString());

        var list = await GetJsonAsync(director, "/api/FeePlans");
        Assert.True(list.GetProperty("data").GetArrayLength() >= 3);
    }

    [Fact]
    public async Task P053_Teacher_and_student_cannot_manage_fees()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateStandaloneClassAsync(director, teacherId);

        using var teacherPut = AuthedJson(teacher, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "No",
            amount = 10
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherPut)).StatusCode);

        using var studentGet = new HttpRequestMessage(HttpMethod.Get, "/api/FeePlans");
        studentGet.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(studentGet)).StatusCode);
    }

    [Fact]
    public async Task P053_Negative_amount_and_xor_scope_are_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateStandaloneClassAsync(director, teacherId);

        using var negative = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Bad",
            amount = -1
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(negative)).StatusCode);

        using var both = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            courseId = 1,
            title = "Both",
            amount = 10
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(both)).StatusCode);

        using var neither = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            title = "Neither",
            amount = 10
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(neither)).StatusCode);
    }

    [Fact]
    public async Task P053_Upsert_updates_existing_class_amount()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateStandaloneClassAsync(director, teacherId);

        using var first = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Morning",
            amount = 500_000
        });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();

        using var second = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Morning",
            amount = 750_000
        });
        var res = await _client.SendAsync(second);
        res.EnsureSuccessStatusCode();
        Assert.Equal(750_000, JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("amount").GetDecimal());

        var resolved = await GetJsonAsync(director, $"/api/FeePlans/resolve?classId={classId}");
        Assert.Equal(750_000, resolved.GetProperty("data").GetProperty("amount").GetDecimal());
    }

    private async Task<(int CourseId, int ClassId, int TermId)> SeedCourseClassAsync(
        string token,
        int teacherUserId)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(token, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Fee {suffix}",
            code = $"F{suffix}"[..8]
        });
        var programId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "Fee Course",
            levelCode = "B1",
            defaultCapacity = 8,
            defaultDurationMinutes = 60
        });
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var createClass = AuthedJson(token, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new
        {
            termId,
            teacherUserId
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(createClass)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (courseId, classId, termId);
    }

    private async Task<int> CreateStandaloneClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Fee {Guid.NewGuid():N}"[..14],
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
