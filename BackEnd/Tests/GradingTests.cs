using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class GradingTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GradingTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P037_Teacher_grades_with_score_and_feedback()
    {
        var seeded = await SeedSubmittedAsync();

        using var grade = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 8, feedback = "Clear structure." });
        var res = await _client.SendAsync(grade);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(8, data.GetProperty("score").GetInt32());
        Assert.Equal("Clear structure.", data.GetProperty("feedback").GetString());
        Assert.Equal(2, data.GetProperty("status").GetInt32());

        var mine = await GetJsonAsync(seeded.Student, $"/api/Assignments/{seeded.AssignmentId}/submission");
        var sub = mine.GetProperty("data").GetProperty("submission");
        Assert.Equal(8, sub.GetProperty("score").GetInt32());
        Assert.Equal("Clear structure.", sub.GetProperty("feedback").GetString());
        Assert.Equal(2, sub.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task P037_Score_cannot_exceed_max_score()
    {
        var seeded = await SeedSubmittedAsync();

        using var grade = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 11, feedback = "Too high" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(grade)).StatusCode);
    }

    [Fact]
    public async Task P037_Queue_lists_submitted_not_drafts()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId);

        using var draft = AuthedJson(student, HttpMethod.Put,
            $"/api/Assignments/{assignmentId}/submission",
            new { bodyText = "Draft only" });
        (await _client.SendAsync(draft)).EnsureSuccessStatusCode();

        var emptyQueue = await GetJsonAsync(teacher, $"/api/Assignments/{assignmentId}/submissions");
        Assert.Empty(emptyQueue.GetProperty("data").EnumerateArray());

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Ready" });
        (await _client.SendAsync(submit)).EnsureSuccessStatusCode();

        var queue = await GetJsonAsync(teacher, $"/api/Assignments/{assignmentId}/submissions");
        var items = queue.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal(1, items[0].GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(items[0].GetProperty("studentName").GetString()));
    }

    [Fact]
    public async Task P037_Student_cannot_grade()
    {
        var seeded = await SeedSubmittedAsync();
        using var grade = AuthedJson(seeded.Student, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 10, feedback = "Self" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(grade)).StatusCode);
    }

    [Fact]
    public async Task P045_Writing_rubric_three_criteria_set_score()
    {
        var seeded = await SeedSubmittedAsync();

        using var grade = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new
            {
                score = 0,
                feedback = "Balanced writing.",
                rubricContent = 8,
                rubricOrganization = 7,
                rubricLanguage = 9
            });
        var res = await _client.SendAsync(grade);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(8, data.GetProperty("score").GetInt32());
        Assert.Equal(8, data.GetProperty("rubricContent").GetInt32());
        Assert.Equal(7, data.GetProperty("rubricOrganization").GetInt32());
        Assert.Equal(9, data.GetProperty("rubricLanguage").GetInt32());

        var mine = await GetJsonAsync(seeded.Student, $"/api/Assignments/{seeded.AssignmentId}/submission");
        var sub = mine.GetProperty("data").GetProperty("submission");
        Assert.Equal(8, sub.GetProperty("score").GetInt32());
        Assert.Equal(8, sub.GetProperty("rubricContent").GetInt32());
        Assert.Equal(7, sub.GetProperty("rubricOrganization").GetInt32());
        Assert.Equal(9, sub.GetProperty("rubricLanguage").GetInt32());
    }

    [Fact]
    public async Task P045_Incomplete_rubric_rejected()
    {
        var seeded = await SeedSubmittedAsync();

        using var grade = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 8, feedback = "Partial", rubricContent = 8 });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(grade)).StatusCode);
    }

    [Fact]
    public async Task P037_Other_teacher_cannot_grade()
    {
        var seeded = await SeedSubmittedAsync();
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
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
        var other = await LoginAsync(otherEmail, "Teacher#12345");

        using var grade = AuthedJson(other, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 5, feedback = "No" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(grade)).StatusCode);
    }

    [Fact]
    public async Task P037_Cannot_grade_draft()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId);

        using var draft = AuthedJson(student, HttpMethod.Put,
            $"/api/Assignments/{assignmentId}/submission",
            new { bodyText = "Not ready" });
        var draftRes = await _client.SendAsync(draft);
        draftRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await draftRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var grade = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 1, feedback = "Too soon" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(grade)).StatusCode);
    }

    [Fact]
    public async Task P037_Regrade_updates_score_and_feedback()
    {
        var seeded = await SeedSubmittedAsync();
        using var first = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 6, feedback = "First" });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();

        using var second = AuthedJson(seeded.Teacher, HttpMethod.Post,
            $"/api/Assignments/{seeded.AssignmentId}/submissions/{seeded.SubmissionId}/grade",
            new { score = 9, feedback = "Revised" });
        var res = await _client.SendAsync(second);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(9, data.GetProperty("score").GetInt32());
        Assert.Equal("Revised", data.GetProperty("feedback").GetString());
        Assert.Equal(2, data.GetProperty("status").GetInt32());
    }

    private async Task<(string Teacher, string Student, int AssignmentId, int SubmissionId)> SeedSubmittedAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var assignmentId = await CreateAssignmentAsync(teacher, classId);

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Essay for grading." });
        var res = await _client.SendAsync(submit);
        res.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (teacher, student, assignmentId, submissionId);
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P037 work",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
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
            title = $"Grd {Guid.NewGuid():N}"[..14],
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
