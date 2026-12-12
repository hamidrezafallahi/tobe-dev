using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class CatalogTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CatalogTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P015_Student_cannot_manage_catalog()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Programs");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P015_Staff_can_create_program_and_course()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"GE{Guid.NewGuid():N}"[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = $"General {code}",
            code,
            description = "Core track"
        });
        var programRes = await _client.SendAsync(createProgram);
        Assert.Equal(HttpStatusCode.OK, programRes.StatusCode);
        var programId = JsonDocument.Parse(await programRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "General English A2",
            levelCode = "A2",
            defaultCapacity = 8,
            defaultDurationMinutes = 90
        });
        var courseRes = await _client.SendAsync(createCourse);
        Assert.Equal(HttpStatusCode.OK, courseRes.StatusCode);
        var course = JsonDocument.Parse(await courseRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(8, course.GetProperty("defaultCapacity").GetInt32());
        Assert.Equal("A2", course.GetProperty("levelCode").GetString());
    }

    [Fact]
    public async Task P015_Duplicate_program_code_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"P{Guid.NewGuid():N}"[..8];
        using var first = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = $"One {code}",
            code
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(first)).StatusCode);

        using var dup = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Two {code}",
            code
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(dup)).StatusCode);
    }

    [Fact]
    public async Task P015_Deleted_program_and_course_names_can_be_reused()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var programName = $"Reusable program {suffix}";
        var programCode = $"R{suffix}";

        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = programName,
            code = programCode
        });
        var programResponse = await _client.SendAsync(createProgram);
        programResponse.EnsureSuccessStatusCode();
        var programId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "Reusable course",
            levelCode = "A2",
            defaultCapacity = 8,
            defaultDurationMinutes = 90
        });
        var courseResponse = await _client.SendAsync(createCourse);
        courseResponse.EnsureSuccessStatusCode();
        var courseId = JsonDocument.Parse(await courseResponse.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var deleteCourse = new HttpRequestMessage(HttpMethod.Delete, $"/api/Courses/{courseId}");
        deleteCourse.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        (await _client.SendAsync(deleteCourse)).EnsureSuccessStatusCode();

        using var deleteProgram = new HttpRequestMessage(HttpMethod.Delete, $"/api/Programs/{programId}");
        deleteProgram.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        (await _client.SendAsync(deleteProgram)).EnsureSuccessStatusCode();

        using var recreateProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = programName,
            code = programCode
        });
        var recreatedProgramResponse = await _client.SendAsync(recreateProgram);
        recreatedProgramResponse.EnsureSuccessStatusCode();
        var recreatedProgramId = JsonDocument.Parse(await recreatedProgramResponse.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var recreateCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId = recreatedProgramId,
            name = "Reusable course",
            levelCode = "A2",
            defaultCapacity = 8,
            defaultDurationMinutes = 90
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(recreateCourse)).StatusCode);
    }

    [Fact]
    public async Task P015_Can_create_class_from_course_defaults()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Kids {suffix}",
            code = $"K{suffix}"[..8]
        });
        var programId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "Kids Pre-A1",
            levelCode = "Pre-A1",
            defaultCapacity = 6,
            defaultDurationMinutes = 60
        });
        var courseRes = await _client.SendAsync(createCourse);
        courseRes.EnsureSuccessStatusCode();
        var courseId = JsonDocument.Parse(await courseRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var termId = await FirstOpenTermIdAsync(director);
        using var createClass = AuthedJson(director, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new
        {
            termId
        });
        var classRes = await _client.SendAsync(createClass);
        Assert.Equal(HttpStatusCode.OK, classRes.StatusCode);
        var cls = JsonDocument.Parse(await classRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Kids Pre-A1", cls.GetProperty("title").GetString());
        Assert.Equal("Pre-A1", cls.GetProperty("level").GetString());
        Assert.Equal(6, cls.GetProperty("capacity").GetInt32());
        Assert.Equal(courseId, cls.GetProperty("courseId").GetInt32());
        Assert.Equal(termId, cls.GetProperty("termId").GetInt32());
    }

    [Fact]
    public async Task P015_Inactive_course_cannot_spawn_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Biz {suffix}",
            code = $"B{suffix}"[..8]
        });
        var programId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "Business C1",
            levelCode = "C1",
            defaultCapacity = 10,
            defaultDurationMinutes = 90
        });
        var courseJson = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var courseId = courseJson.GetProperty("id").GetInt32();

        using var deactivate = AuthedJson(director, HttpMethod.Put, $"/api/Courses/{courseId}", new
        {
            name = "Business C1",
            levelCode = "C1",
            defaultCapacity = 10,
            defaultSessionCount = (int?)null,
            defaultDurationMinutes = 90,
            syllabusSummary = (string?)null,
            isActive = false
        });
        (await _client.SendAsync(deactivate)).EnsureSuccessStatusCode();

        var termId = await FirstOpenTermIdAsync(director);
        using var createClass = AuthedJson(director, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new { termId });
        var classRes = await _client.SendAsync(createClass);
        Assert.Equal(HttpStatusCode.BadRequest, classRes.StatusCode);
    }

    [Fact]
    public async Task P015_Course_capacity_above_ten_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var json = await GetJsonAsync(director, "/api/Programs");
        var programId = json.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = $"Overflow {Guid.NewGuid():N}"[..12],
            levelCode = "B2",
            defaultCapacity = 11,
            defaultDurationMinutes = 90
        });
        var res = await _client.SendAsync(createCourse);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Direct_program_classes_have_independent_levels_and_plans()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"PC{Guid.NewGuid():N}"[..10];
        using var programRequest = AuthedJson(director, HttpMethod.Post, "/api/Programs", new { name = $"Teen {code}", code });
        var programResponse = await _client.SendAsync(programRequest);
        programResponse.EnsureSuccessStatusCode();
        var programId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var termId = await FirstOpenTermIdAsync(director);
        foreach (var (level, count, duration) in new[] { ("A1", 24, 90), ("A2", 30, 60) })
        {
            using var request = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
            {
                title = $"{code} {level}", level, termId, programId, capacity = 8,
                plannedSessionCount = count, sessionDurationMinutes = duration
            });
            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            var detail = (await GetJsonAsync(director, $"/api/Classes/{created.GetProperty("id").GetInt32()}")).GetProperty("data");
            Assert.Equal(programId, detail.GetProperty("programId").GetInt32());
            Assert.Equal(level, detail.GetProperty("level").GetString());
            Assert.Equal(count, detail.GetProperty("plannedSessionCount").GetInt32());
            Assert.Equal(duration, detail.GetProperty("sessionDurationMinutes").GetInt32());
        }
        using var missing = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = "Missing program", level = "A1", termId, programId = int.MaxValue,
            plannedSessionCount = 24, sessionDurationMinutes = 90
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(missing)).StatusCode);
        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/Programs/{programId}");
        delete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(delete)).StatusCode);
    }

    [Fact]
    public async Task Direct_class_plan_can_be_updated_without_losing_legacy_compatibility()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"PE{Guid.NewGuid():N}"[..10];
        using var programRequest = AuthedJson(director, HttpMethod.Post, "/api/Programs", new { name = $"Plan {code}", code });
        var programResponse = await _client.SendAsync(programRequest);
        programResponse.EnsureSuccessStatusCode();
        var programId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var termId = await FirstOpenTermIdAsync(director);
        using var create = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = code, level = "A1", termId, programId, capacity = 8,
            plannedSessionCount = 24, sessionDurationMinutes = 90, syllabusSummary = "Unit 1"
        });
        var created = await _client.SendAsync(create);
        created.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var update = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "A2", termId, capacity = 8, isActive = true,
            programId, plannedSessionCount = 30, sessionDurationMinutes = 60, syllabusSummary = "Unit 2"
        });
        (await _client.SendAsync(update)).EnsureSuccessStatusCode();
        using var oldClient = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B1", termId, capacity = 8, isActive = true
        });
        (await _client.SendAsync(oldClient)).EnsureSuccessStatusCode();
        using var invalid = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B2", termId, capacity = 8, isActive = true,
            plannedSessionCount = 0
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalid)).StatusCode);
        var detail = (await GetJsonAsync(director, $"/api/Classes/{id}")).GetProperty("data");
        Assert.Equal("B1", detail.GetProperty("level").GetString());
        Assert.Equal(programId, detail.GetProperty("programId").GetInt32());
        Assert.Equal(30, detail.GetProperty("plannedSessionCount").GetInt32());
        Assert.Equal(60, detail.GetProperty("sessionDurationMinutes").GetInt32());
        Assert.Equal("Unit 2", detail.GetProperty("syllabusSummary").GetString());
        Assert.Equal($"Plan {code}", detail.GetProperty("programName").GetString());
        using var tooLong = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B2", termId, capacity = 8, isActive = true,
            syllabusSummary = new string('x', 2001)
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(tooLong)).StatusCode);
        using var clear = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B1", termId, capacity = 8, isActive = true,
            syllabusSummary = ""
        });
        (await _client.SendAsync(clear)).EnsureSuccessStatusCode();
        var cleared = (await GetJsonAsync(director, $"/api/Classes/{id}")).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("syllabusSummary").ValueKind);
    }

    private async Task<int> FirstOpenTermIdAsync(string token)
    {
        var json = await GetJsonAsync(token, "/api/Terms");
        foreach (var term in json.GetProperty("data").EnumerateArray())
        {
            if (term.GetProperty("status").GetString() != "Closed")
                return term.GetProperty("id").GetInt32();
        }

        throw new InvalidOperationException("No open term in seed.");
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
