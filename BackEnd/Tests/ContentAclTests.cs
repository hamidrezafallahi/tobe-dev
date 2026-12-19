using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ContentAclTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ContentAclTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P048_Student_cannot_read_other_class_content()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");

        var ownClassId = await CreateClassAsync(director, teacherId);
        var otherClassId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, ownClassId, student.Id);

        var ownTitle = $"OwnLib-{Guid.NewGuid():N}"[..18];
        var secretTitle = $"SecretLib-{Guid.NewGuid():N}"[..18];
        var ownLibraryId = await CreateLibraryItemAsync(teacher, ownTitle, "/files/own-notes.pdf");
        var secretLibraryId = await CreateLibraryItemAsync(teacher, secretTitle, "/files/secret-b.pdf");

        await PublishModuleWithLibraryAsync(teacher, ownClassId, "Week A", ownLibraryId);
        await PublishModuleWithLibraryAsync(teacher, otherClassId, "Week B", secretLibraryId);
        await CreateAssignmentAsync(teacher, otherClassId, "Other class essay");
        await CreateQuizAsync(teacher, otherClassId, "Other class quiz");

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Modules/learning-path?classId={otherClassId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Modules?classId={otherClassId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Assignments?classId={otherClassId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Quizzes?classId={otherClassId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Library?classId={otherClassId}"));

        var ownPath = await GetJsonAsync(studentToken, $"/api/Modules/learning-path?classId={ownClassId}");
        Assert.Contains(ownTitle, ownPath.GetProperty("data").ToString());
        Assert.DoesNotContain(secretTitle, ownPath.GetProperty("data").ToString());

        var catalog = await GetJsonAsync(studentToken, "/api/Library");
        var catalogJson = catalog.GetProperty("data").ToString();
        Assert.Contains(ownTitle, catalogJson);
        Assert.DoesNotContain(secretTitle, catalogJson);

        var staffCatalog = await GetJsonAsync(director, "/api/Library");
        Assert.Contains(secretTitle, staffCatalog.GetProperty("data").ToString());
    }

    [Fact]
    public async Task P048_Dropped_student_cannot_read_class_content()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var classId = await CreateClassAsync(director, teacherId);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student.Id
        });
        var enrollRes = await _client.SendAsync(enroll);
        enrollRes.EnsureSuccessStatusCode();
        var enrollmentId = JsonDocument.Parse(await enrollRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var libraryId = await CreateLibraryItemAsync(teacher, "After drop", "/files/after-drop.pdf");
        await PublishModuleWithLibraryAsync(teacher, classId, "Week 1", libraryId);

        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/drop", new
        {
            note = "Left class"
        });
        (await _client.SendAsync(drop)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Modules/learning-path?classId={classId}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(studentToken, $"/api/Library?classId={classId}"));

        var catalog = await GetJsonAsync(studentToken, "/api/Library");
        Assert.DoesNotContain("After drop", catalog.GetProperty("data").ToString());
    }

    [Fact]
    public async Task P048_Student_library_hides_unpublished_module_files()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        var draftTitle = $"DraftLib-{Guid.NewGuid():N}"[..18];
        var liveTitle = $"LiveLib-{Guid.NewGuid():N}"[..18];
        var draftId = await CreateLibraryItemAsync(teacher, draftTitle, "/files/draft.pdf");
        var liveId = await CreateLibraryItemAsync(teacher, liveTitle, "/files/live.pdf");

        await CreateModuleWithLibraryAsync(teacher, classId, "Draft week", draftId, publish: false);
        await PublishModuleWithLibraryAsync(teacher, classId, "Live week", liveId);

        var catalog = await GetJsonAsync(studentToken, "/api/Library");
        var json = catalog.GetProperty("data").ToString();
        Assert.Contains(liveTitle, json);
        Assert.DoesNotContain(draftTitle, json);
    }

    private async Task PublishModuleWithLibraryAsync(string token, int classId, string title, int libraryItemId)
        => await CreateModuleWithLibraryAsync(token, classId, title, libraryItemId, publish: true);

    private async Task CreateModuleWithLibraryAsync(
        string token,
        int classId,
        string title,
        int libraryItemId,
        bool publish)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Modules", new { classId, title });
        var createRes = await _client.SendAsync(create);
        createRes.EnsureSuccessStatusCode();
        var moduleId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        if (publish)
        {
            using var put = AuthedJson(token, HttpMethod.Put, $"/api/Modules/{moduleId}", new
            {
                title,
                isPublished = true
            });
            (await _client.SendAsync(put)).EnsureSuccessStatusCode();
        }

        using var link = AuthedJson(token, HttpMethod.Post, $"/api/Modules/{moduleId}/items/library", new
        {
            libraryItemId
        });
        (await _client.SendAsync(link)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateLibraryItemAsync(string token, string title, string filePath)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "ACL test",
            mediaType = 0,
            filePath,
            mimeType = "application/pdf"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task CreateAssignmentAsync(string token, int classId, string title)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title,
            instructions = "Do not leak.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 0,
            allowLate = false,
            moduleId = (int?)null
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task CreateQuizAsync(string token, int classId, string title)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Quizzes", new
        {
            classId,
            title,
            maxScore = 10,
            isPublished = true,
            questions = new object[]
            {
                new
                {
                    prompt = "Secret prompt?",
                    type = 1,
                    sortOrder = 1,
                    choices = new object[]
                    {
                        new { text = "True", isCorrect = true, sortOrder = 0 },
                        new { text = "False", isCorrect = false, sortOrder = 1 }
                    }
                }
            }
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Acl {Guid.NewGuid():N}"[..14],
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

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"acl{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "ACL",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (id, email);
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

    private async Task<HttpStatusCode> StatusAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await _client.SendAsync(req)).StatusCode;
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
