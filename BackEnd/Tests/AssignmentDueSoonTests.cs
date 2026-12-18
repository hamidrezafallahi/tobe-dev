using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using LanguageInstitute.Infrastructure.Persistence;
using Xunit;

namespace LanguageInstitute.Tests;

public class AssignmentDueSoonTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public AssignmentDueSoonTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _factory.EmailSender.Clear();
    }

    [Fact]
    public async Task P051_Due_soon_creates_in_app_and_email_once()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        await CreateAssignmentAsync(teacher, classId, "Essay due soon", DateTime.UtcNow.AddHours(2));

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var items = mine.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, n =>
            n.GetProperty("templateKey").GetString() == "assignment.dueSoon"
            && n.GetProperty("body").GetString()!.Contains("Essay due soon"));

        Assert.Contains(_factory.EmailSender.Sent, m =>
            m.ToEmail == student.Email.ToLowerInvariant()
            && m.Subject.Contains("مهلت تکلیف نزدیک"));
        var firstCount = _factory.EmailSender.Sent.Count(m =>
            m.ToEmail == student.Email.ToLowerInvariant() && m.Subject.Contains("مهلت تکلیف نزدیک"));

        (await GetJsonAsync(studentToken, "/api/Notifications/mine")).GetProperty("isSuccess");
        var secondCount = _factory.EmailSender.Sent.Count(m =>
            m.ToEmail == student.Email.ToLowerInvariant() && m.Subject.Contains("مهلت تکلیف نزدیک"));
        Assert.Equal(firstCount, secondCount);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logs = await db.EmailNotificationLogs
            .Where(l => l.UserId == student.Id && l.TemplateKey == "assignment.dueSoon")
            .ToListAsync();
        Assert.Single(logs);
    }

    [Fact]
    public async Task P051_Far_due_or_submitted_is_not_notified()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        await CreateAssignmentAsync(teacher, classId, "Far homework", DateTime.UtcNow.AddDays(5));
        var soonId = await CreateAssignmentAsync(teacher, classId, "Already in", DateTime.UtcNow.AddHours(3));

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        using var submit = AuthedJson(studentToken, HttpMethod.Post,
            $"/api/Assignments/{soonId}/submission/submit",
            new { bodyText = "Done." });
        (await _client.SendAsync(submit)).EnsureSuccessStatusCode();

        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var keys = mine.GetProperty("data").GetProperty("items").EnumerateArray()
            .Select(n => n.GetProperty("templateKey").GetString())
            .ToList();
        Assert.DoesNotContain("assignment.dueSoon", keys);
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId, string title, DateTime dueAtUtc)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title,
            instructions = "Due soon test",
            dueAtUtc,
            maxScore = 10,
            submissionType = 1,
            allowLate = false,
            moduleId = (int?)null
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Due {Guid.NewGuid():N}"[..14],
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
        var email = $"due{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Due",
    lastName = "Soon Student",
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
