using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class HomeworkInboxTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public HomeworkInboxTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P050_Student_inbox_splits_open_and_past_and_hides_other_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");

        var ownClassId = await CreateClassAsync(director, teacherId);
        var otherClassId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, ownClassId, student.Id);

        await CreateAssignmentAsync(teacher, ownClassId, "Open essay", DateTime.UtcNow.AddDays(5));
        await CreateAssignmentAsync(teacher, ownClassId, "Past worksheet", DateTime.UtcNow.AddDays(-2));
        await CreateAssignmentAsync(teacher, otherClassId, "Secret homework", DateTime.UtcNow.AddDays(3));

        var inbox = await GetJsonAsync(studentToken, "/api/Assignments/inbox");
        var open = inbox.GetProperty("data").GetProperty("open").EnumerateArray().ToList();
        var past = inbox.GetProperty("data").GetProperty("past").EnumerateArray().ToList();

        Assert.Single(open);
        Assert.Equal("Open essay", open[0].GetProperty("title").GetString());
        Assert.Equal(ownClassId, open[0].GetProperty("classId").GetInt32());
        Assert.Single(past);
        Assert.Equal("Past worksheet", past[0].GetProperty("title").GetString());

        var json = inbox.GetProperty("data").ToString();
        Assert.DoesNotContain("Secret homework", json);
    }

    [Fact]
    public async Task P050_Teacher_cannot_read_student_inbox()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Assignments/inbox");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    private async Task CreateAssignmentAsync(string token, int classId, string title, DateTime dueAtUtc)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title,
            instructions = "Inbox test",
            dueAtUtc,
            maxScore = 10,
            submissionType = 1,
            allowLate = false,
            moduleId = (int?)null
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
            title = $"Hw {Guid.NewGuid():N}"[..14],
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
        var email = $"hw{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Inbox",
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
