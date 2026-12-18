using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class GradebookTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GradebookTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P042_Teacher_sees_default_weights()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var json = await GetJsonAsync(teacher, $"/api/Gradebook?classId={classId}");
        var weights = json.GetProperty("data").GetProperty("weights");
        Assert.Equal(20, weights.GetProperty("attendancePercent").GetInt32());
        Assert.Equal(40, weights.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(40, weights.GetProperty("quizzesPercent").GetInt32());
    }

    [Fact]
    public async Task P042_Homework_score_applies_default_weight()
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
            new { bodyText = "Done" });
        var submitRes = await _client.SendAsync(submit);
        submitRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var grade = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 8, feedback = "Good" });
        (await _client.SendAsync(grade)).EnsureSuccessStatusCode();

        var json = await GetJsonAsync(teacher, $"/api/Gradebook?classId={classId}");
        var row = json.GetProperty("data").GetProperty("rows").EnumerateArray()
            .First(r => r.GetProperty("studentUserId").GetInt32() == studentId);
        Assert.Equal(80, row.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(32, row.GetProperty("finalPercent").GetInt32());
        Assert.Equal(1, row.GetProperty("gradedAssignmentCount").GetInt32());
        Assert.Equal(1, row.GetProperty("assignmentCount").GetInt32());
    }

    [Fact]
    public async Task P042_Student_cannot_view_class_gradebook()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");

        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/Gradebook?classId={classId}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P042_Other_teacher_cannot_view_gradebook()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var otherEmail = $"gb{Guid.NewGuid():N}"[..12] + "@institute.local";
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

        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/Gradebook?classId={classId}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otherTeacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P043_Class_weights_saved_and_applied()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        using var put = AuthedJson(teacher, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            classId,
            attendancePercent = 10,
            homeworkPercent = 50,
            quizzesPercent = 40
        });
        (await _client.SendAsync(put)).EnsureSuccessStatusCode();

        var assignmentId = await CreateAssignmentAsync(teacher, classId);
        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Done" });
        var submitRes = await _client.SendAsync(submit);
        submitRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var grade = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 8, feedback = "Good" });
        (await _client.SendAsync(grade)).EnsureSuccessStatusCode();

        var json = await GetJsonAsync(teacher, $"/api/Gradebook?classId={classId}");
        var weights = json.GetProperty("data").GetProperty("weights");
        Assert.Equal(10, weights.GetProperty("attendancePercent").GetInt32());
        Assert.Equal(50, weights.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(40, weights.GetProperty("quizzesPercent").GetInt32());
        Assert.Equal("Class", weights.GetProperty("source").GetString());
        var row = json.GetProperty("data").GetProperty("rows").EnumerateArray()
            .First(r => r.GetProperty("studentUserId").GetInt32() == studentId);
        Assert.Equal(80, row.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(40, row.GetProperty("finalPercent").GetInt32());
    }

    [Fact]
    public async Task P043_Weights_not_summing_to_100_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var put = AuthedJson(teacher, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            classId,
            attendancePercent = 10,
            homeworkPercent = 10,
            quizzesPercent = 10
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(put)).StatusCode);
    }

    [Fact]
    public async Task P043_Course_policy_applies_until_class_override()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            name = $"GbP {suffix}",
            code = $"G{suffix}"[..8]
        });
        var catalogCourseId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        { code = Guid.NewGuid().ToString("N"),

            name = $"GB Course {suffix}"});
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var terms = await GetJsonAsync(director, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var createClass = AuthedJson(director, HttpMethod.Post, "/api/Classes", new { courseId = courseId, title = "Fixture class", level = "B1", capacity = 8, plannedSessionCount = 12, sessionDurationMinutes = 60,
            termId
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(createClass)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var putCourse = AuthedJson(director, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            courseId,
            attendancePercent = 10,
            homeworkPercent = 50,
            quizzesPercent = 40
        });
        (await _client.SendAsync(putCourse)).EnsureSuccessStatusCode();

        var inherited = await GetJsonAsync(director, $"/api/Gradebook?classId={classId}");
        var inheritedWeights = inherited.GetProperty("data").GetProperty("weights");
        Assert.Equal(10, inheritedWeights.GetProperty("attendancePercent").GetInt32());
        Assert.Equal(50, inheritedWeights.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(40, inheritedWeights.GetProperty("quizzesPercent").GetInt32());
        Assert.Equal("Course", inheritedWeights.GetProperty("source").GetString());

        using var putClass = AuthedJson(director, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            classId,
            attendancePercent = 30,
            homeworkPercent = 30,
            quizzesPercent = 40
        });
        (await _client.SendAsync(putClass)).EnsureSuccessStatusCode();

        var overridden = await GetJsonAsync(director, $"/api/Gradebook?classId={classId}");
        var classWeights = overridden.GetProperty("data").GetProperty("weights");
        Assert.Equal(30, classWeights.GetProperty("attendancePercent").GetInt32());
        Assert.Equal(30, classWeights.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(40, classWeights.GetProperty("quizzesPercent").GetInt32());
        Assert.Equal("Class", classWeights.GetProperty("source").GetString());
    }

    [Fact]
    public async Task P043_Student_cannot_put_weights()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");

        using var put = AuthedJson(student, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            classId,
            attendancePercent = 10,
            homeworkPercent = 50,
            quizzesPercent = 40
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(put)).StatusCode);
    }

    [Fact]
    public async Task P043_Teacher_cannot_put_course_weights()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            name = $"GbT {suffix}",
            code = $"T{suffix}"[..8]
        });
        var catalogCourseId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        { code = Guid.NewGuid().ToString("N"),

            name = "GB Teacher Course"});
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var put = AuthedJson(teacher, HttpMethod.Put, "/api/Gradebook/weights", new
        {
            courseId,
            attendancePercent = 10,
            homeworkPercent = 50,
            quizzesPercent = 40
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(put)).StatusCode);
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "GB homework",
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
            title = $"Gb {Guid.NewGuid():N}"[..14],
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
