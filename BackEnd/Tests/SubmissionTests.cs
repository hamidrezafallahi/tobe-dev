using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class SubmissionTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public SubmissionTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P036_Enrolled_student_submits_text()
    {
        var (student, assignmentId) = await SeedTextAssignmentAsync();

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "My essay body." });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("status").GetInt32());
        Assert.Equal("My essay body.", data.GetProperty("bodyText").GetString());
        Assert.False(data.GetProperty("isLate").GetBoolean());

        var mine = await GetJsonAsync(student, $"/api/Assignments/{assignmentId}/submission");
        Assert.True(mine.GetProperty("data").GetProperty("exists").GetBoolean());
        Assert.Equal(1, mine.GetProperty("data").GetProperty("submission").GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task P036_Student_saves_draft_then_submits()
    {
        var (student, assignmentId) = await SeedTextAssignmentAsync();

        using var draft = AuthedJson(student, HttpMethod.Put,
            $"/api/Assignments/{assignmentId}/submission",
            new { bodyText = "Draft text" });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(draft)).StatusCode);

        var mine = await GetJsonAsync(student, $"/api/Assignments/{assignmentId}/submission");
        var sub = mine.GetProperty("data").GetProperty("submission");
        Assert.Equal(0, sub.GetProperty("status").GetInt32());
        var id = sub.GetProperty("id").GetInt32();

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Final text" });
        (await _client.SendAsync(submit)).EnsureSuccessStatusCode();

        var after = await GetJsonAsync(student, $"/api/Assignments/{assignmentId}/submission");
        var submitted = after.GetProperty("data").GetProperty("submission");
        Assert.Equal(id, submitted.GetProperty("id").GetInt32());
        Assert.Equal(1, submitted.GetProperty("status").GetInt32());
        Assert.Equal("Final text", submitted.GetProperty("bodyText").GetString());
    }

    [Fact]
    public async Task P036_Student_submits_file_stored_on_volume_path()
    {
        var (student, assignmentId) = await SeedAssignmentAsync(submissionType: 0);

        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("file-bytes"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(bytes, "file", "notes.txt");
        using var req = new HttpRequestMessage(
            HttpMethod.Post, $"/api/Assignments/{assignmentId}/submission/submit")
        {
            Content = form
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var path = data.GetProperty("filePath").GetString();
        Assert.StartsWith("/uploads/submissions/", path);
        Assert.Contains("notes.txt", data.GetProperty("originalFileName").GetString());
        Assert.Equal(1, data.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task P036_Unenrolled_student_cannot_submit()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId, 1);

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Nope" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(submit)).StatusCode);
    }

    [Fact]
    public async Task P036_Cannot_change_after_submit()
    {
        var (student, assignmentId) = await SeedTextAssignmentAsync();
        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Done" });
        (await _client.SendAsync(submit)).EnsureSuccessStatusCode();

        using var again = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Again" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(again)).StatusCode);
    }

    [Fact]
    public async Task P036_Teacher_cannot_submit()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId, 1);

        using var submit = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Teacher text" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(submit)).StatusCode);
    }

    [Fact]
    public async Task P036_Text_assignment_rejects_empty_submit()
    {
        var (student, assignmentId) = await SeedTextAssignmentAsync();
        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(submit)).StatusCode);
    }

    private async Task<(string StudentToken, int AssignmentId)> SeedTextAssignmentAsync()
        => await SeedAssignmentAsync(submissionType: 1);

    private async Task<(string StudentToken, int AssignmentId)> SeedAssignmentAsync(int submissionType)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId, submissionType);
        return (student, assignmentId);
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId, int submissionType)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P036 work",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType,
            allowLate = true,
            moduleId = (int?)null
        });
        var res = await _client.SendAsync(create);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
            title = $"Sub {Guid.NewGuid():N}"[..14],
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
