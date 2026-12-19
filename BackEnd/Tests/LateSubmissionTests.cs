using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class LateSubmissionTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public LateSubmissionTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P038_Rejects_submit_after_due_when_allow_late_false()
    {
        var (student, assignmentId) = await SeedAsync(allowLate: false, dueOffset: TimeSpan.FromMinutes(-5));

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Too late" });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Contains("Late", json.GetProperty("error").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task P038_Allows_late_submit_when_allow_late_true()
    {
        var (student, assignmentId) = await SeedAsync(allowLate: true, dueOffset: TimeSpan.FromMinutes(-5));

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Late but allowed" });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("status").GetInt32());
        Assert.True(data.GetProperty("isLate").GetBoolean());
    }

    [Fact]
    public async Task P038_On_time_submit_when_allow_late_false()
    {
        var (student, assignmentId) = await SeedAsync(allowLate: false, dueOffset: TimeSpan.FromDays(2));

        using var submit = AuthedJson(student, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "On time" });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.False(data.GetProperty("isLate").GetBoolean());
    }

    [Fact]
    public async Task P038_Draft_still_saves_after_due_when_late_rejected()
    {
        var (student, assignmentId) = await SeedAsync(allowLate: false, dueOffset: TimeSpan.FromMinutes(-5));

        using var draft = AuthedJson(student, HttpMethod.Put,
            $"/api/Assignments/{assignmentId}/submission",
            new { bodyText = "Working after due" });
        var res = await _client.SendAsync(draft);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal(0, data.GetProperty("status").GetInt32());
        Assert.Equal("Working after due", data.GetProperty("bodyText").GetString());
    }

    private async Task<(string StudentToken, int AssignmentId)> SeedAsync(bool allowLate, TimeSpan dueOffset)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P038 work",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.Add(dueOffset),
            maxScore = 10,
            submissionType = 1,
            allowLate,
            moduleId = (int?)null
        });
        var res = await _client.SendAsync(create);
        res.EnsureSuccessStatusCode();
        var assignmentId = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (student, assignmentId);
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
            title = $"Late {Guid.NewGuid():N}"[..14],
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
