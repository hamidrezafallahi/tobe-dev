using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class AssignmentTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AssignmentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P035_Student_cannot_create_assignment()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = AuthedJson(student, HttpMethod.Post, "/api/Assignments", CreateBody(classId));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P035_Teacher_creates_assignment_with_due_date_and_max_score()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var dueAt = DateTime.UtcNow.AddDays(7);
        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "Essay — Week 1",
            instructions = "Write 200 words.",
            dueAtUtc = dueAt,
            maxScore = 20,
            submissionType = 1,
            allowLate = false,
            moduleId = (int?)null
        });
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal("Essay — Week 1", created.GetProperty("title").GetString());
        Assert.Equal(20, created.GetProperty("maxScore").GetInt32());
        Assert.Equal(1, created.GetProperty("submissionType").GetInt32());

        var list = await GetJsonAsync(teacher, $"/api/Assignments?classId={classId}");
        var items = list.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal(20, items[0].GetProperty("maxScore").GetInt32());
    }

    [Fact]
    public async Task P035_Enrolled_student_can_list_assignments()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", CreateBody(classId));
        (await _client.SendAsync(create)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(student, $"/api/Assignments?classId={classId}");
        Assert.Single(list.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task P035_Other_teacher_cannot_create_assignment()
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

        using var create = AuthedJson(otherTeacher, HttpMethod.Post, "/api/Assignments", CreateBody(classId));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(create)).StatusCode);
    }

    [Fact]
    public async Task P035_Max_score_must_be_positive()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "Invalid",
            instructions = (string?)null,
            dueAtUtc = DateTime.UtcNow.AddDays(3),
            maxScore = 0,
            submissionType = 0,
            allowLate = false,
            moduleId = (int?)null
        });
        var res = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    private static object CreateBody(int classId) => new
    {
        classId,
        title = "Homework 1",
        instructions = "Complete exercises 1-5.",
        dueAtUtc = DateTime.UtcNow.AddDays(5),
        maxScore = 10,
        submissionType = 0,
        allowLate = true,
        moduleId = (int?)null
    };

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
            title = $"Asg {Guid.NewGuid():N}"[..14],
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
