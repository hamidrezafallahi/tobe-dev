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
        var (courseId, classId, termId) = await SeedClassAsync(director, teacherId);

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

    [Fact]
    public async Task Course_tuition_isolated_across_courses_and_class_overrides()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var (courseId, legacyId, termId) = await SeedClassAsync(director, teacherId);
        var legacy = (await GetJsonAsync(director, $"/api/Classes/{legacyId}")).GetProperty("data");
        var catalogCourseId = await TestCatalog.SeedCourseIdAsync(_client, director);

        async Task<JsonElement> Put(object body)
        {
            using var request = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", body);
            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        }
        async Task<JsonElement> Resolve(int id) =>
            (await GetJsonAsync(director, $"/api/FeePlans/resolve?classId={id}")).GetProperty("data");
        async Task<int> Create(string level)
        {
            using var request = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
            {
                title = $"Direct {level} {Guid.NewGuid():N}", level, termId, courseId = catalogCourseId,
                teacherUserId = teacherId, capacity = 8, plannedSessionCount = 24, sessionDurationMinutes = 90
            });
            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        }
        var a = await Create("A1");
        var b = await Create("A2");
        Assert.False((await Resolve(a)).GetProperty("exists").GetBoolean());
        var defaultPlan = await Put(new { courseId = catalogCourseId, title = "Program default", amount = 1000000 });
        Assert.Equal("Course", defaultPlan.GetProperty("scope").GetString());
        Assert.Equal(catalogCourseId, defaultPlan.GetProperty("courseId").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(defaultPlan.GetProperty("courseName").GetString()));
        Assert.Equal("Course", (await Resolve(a)).GetProperty("source").GetString());
        Assert.Equal(1000000m, (await Resolve(b)).GetProperty("amount").GetDecimal());
        // A legacy class without a course tariff must remain without a fee, not acquire a new price silently.
        Assert.False((await Resolve(legacyId)).GetProperty("exists").GetBoolean());
        await Put(new { courseId, title = "Legacy", amount = 750000 });
        var termPlan = await Put(new { courseId = catalogCourseId, termId, title = "Program term", amount = 2000000 });
        Assert.Equal("CourseTerm", (await Resolve(a)).GetProperty("source").GetString());
        Assert.Equal(2000000m, (await Resolve(b)).GetProperty("amount").GetDecimal());
        var revised = await Put(new { courseId = catalogCourseId, termId, title = "Revised term", amount = 2200000 });
        Assert.Equal(termPlan.GetProperty("id").GetInt32(), revised.GetProperty("id").GetInt32());
        await Put(new { classId = a, title = "Class override", amount = 3000000 });
        Assert.Equal("Class", (await Resolve(a)).GetProperty("source").GetString());
        Assert.Equal(3000000m, (await Resolve(a)).GetProperty("amount").GetDecimal());
        Assert.Equal(2200000m, (await Resolve(b)).GetProperty("amount").GetDecimal());
        Assert.Equal("Course", (await Resolve(legacyId)).GetProperty("source").GetString());
        Assert.Equal(750000m, (await Resolve(legacyId)).GetProperty("amount").GetDecimal());
        var rows = (await GetJsonAsync(director, $"/api/FeePlans?courseId={catalogCourseId}")).GetProperty("data").EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, p => Assert.Equal("Course", p.GetProperty("scope").GetString()));

        using var mixed = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new { courseId = catalogCourseId, classId = a, title = "Mixed", amount = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(mixed)).StatusCode);
        using var invalidTerm = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new { courseId = catalogCourseId, termId = 0, title = "Invalid", amount = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalidTerm)).StatusCode);
        using var missing = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new { courseId = int.MaxValue, title = "Missing", amount = 1 });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missing)).StatusCode);
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var denied = AuthedJson(teacher, HttpMethod.Put, "/api/FeePlans", new { courseId = catalogCourseId, title = "Denied", amount = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(denied)).StatusCode);
    }

    [Fact]
    public async Task Course_with_fee_plan_cannot_be_deleted_even_without_classes()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"PF{Guid.NewGuid():N}"[..12];
        using var create = AuthedJson(director, HttpMethod.Post, "/api/Courses", new { name = code, code });
        var response = await _client.SendAsync(create);
        response.EnsureSuccessStatusCode();
        var catalogCourseId = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var put = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new { courseId = catalogCourseId, title = "Fee", amount = 0 });
        (await _client.SendAsync(put)).EnsureSuccessStatusCode();
        using var delete = AuthedJson(director, HttpMethod.Delete, $"/api/Courses/{catalogCourseId}", new { });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(delete)).StatusCode);
        var plans = (await GetJsonAsync(director, $"/api/FeePlans?courseId={catalogCourseId}")).GetProperty("data");
        Assert.Single(plans.EnumerateArray());
        Assert.Equal(0m, plans[0].GetProperty("amount").GetDecimal());
    }

    private async Task<(int CourseId, int ClassId, int TermId)> SeedClassAsync(
        string token,
        int teacherUserId)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        {
            name = $"Fee {suffix}",
            code = $"F{suffix}"[..8]
        });
        var catalogCourseId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        { code = Guid.NewGuid().ToString("N"),

            name = $"Fee Course {suffix}"});
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var createClass = AuthedJson(token, HttpMethod.Post, "/api/Classes", new { courseId = courseId, title = "Fixture class", level = "B1", capacity = 8, plannedSessionCount = 12, sessionDurationMinutes = 60,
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
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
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
