using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ModuleContentTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ModuleContentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P034_Teacher_links_library_and_grammar_student_sees_ordered_path()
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

        var libraryId = await CreateLibraryItemAsync(teacher, "Reading A", "/files/reading-a.pdf");
        var grammarId = await CreateGrammarLessonAsync(director, "Present Simple", "present-simple", published: true);
        var draftGrammarId = await CreateGrammarLessonAsync(director, "Draft Lesson", "draft-lesson", published: false);

        var libraryItemId = await LinkLibraryAsync(teacher, moduleId, libraryId);
        var grammarItemId = await LinkGrammarAsync(teacher, moduleId, grammarId);
        var draftItemId = await LinkGrammarAsync(teacher, moduleId, draftGrammarId);

        using var reorder = AuthedJson(teacher, HttpMethod.Put, $"/api/Modules/{moduleId}/items/reorder", new
        {
            itemIds = new[] { grammarItemId, libraryItemId, draftItemId }
        });
        (await _client.SendAsync(reorder)).EnsureSuccessStatusCode();

        var teacherPath = await GetJsonAsync(teacher, $"/api/Modules/learning-path?classId={classId}");
        var teacherModules = teacherPath.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(teacherModules);
        var teacherItems = teacherModules[0].GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, teacherItems.Count);
        Assert.Equal(1, teacherItems[0].GetProperty("contentType").GetInt32());
        Assert.Equal("Present Simple", teacherItems[0].GetProperty("title").GetString());

        var studentPath = await GetJsonAsync(student, $"/api/Modules/learning-path?classId={classId}");
        var studentModules = studentPath.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(studentModules);
        var studentItems = studentModules[0].GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, studentItems.Count);
        Assert.Equal(1, studentItems[0].GetProperty("contentType").GetInt32());
        Assert.Equal(0, studentItems[1].GetProperty("contentType").GetInt32());
        Assert.Equal("present-simple", studentItems[0].GetProperty("slug").GetString());
    }

    [Fact]
    public async Task P034_Student_cannot_see_unpublished_modules()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        await CreateModuleAsync(teacher, classId, "Draft module");

        var path = await GetJsonAsync(student, $"/api/Modules/learning-path?classId={classId}");
        Assert.Empty(path.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task P034_Not_enrolled_student_gets_forbidden()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        await CreateModuleAsync(teacher, classId, "Week 1");

        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/Modules/learning-path?classId={classId}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P034_Other_teacher_cannot_link_module_items()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var moduleId = await CreateModuleAsync(teacher, classId, "Week 1");
        var libraryId = await CreateLibraryItemAsync(teacher, "Doc", "/files/doc.pdf");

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

        using var link = AuthedJson(otherTeacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/library", new
        {
            libraryItemId = libraryId
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(link)).StatusCode);
    }

    private async Task<int> LinkLibraryAsync(string token, int moduleId, int libraryItemId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, $"/api/Modules/{moduleId}/items/library", new
        {
            libraryItemId
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> LinkGrammarAsync(string token, int moduleId, int grammarLessonId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, $"/api/Modules/{moduleId}/items/grammar", new
        {
            grammarLessonId
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateLibraryItemAsync(string token, string title, string filePath)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "Test item",
            mediaType = 0,
            filePath,
            mimeType = "application/pdf"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateGrammarLessonAsync(
        string token,
        string title,
        string slug,
        bool published)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Grammar", new
        {
            title,
            slug,
            summary = "Summary",
            level = "B1",
            contentHtml = "<p>Test</p>",
            contentMd = "Test",
            pdfPath = (string?)null,
            isPublished = published
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
