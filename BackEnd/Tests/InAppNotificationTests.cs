using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class InAppNotificationTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public InAppNotificationTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P030_Announcement_creates_in_app_notification_for_enrolled_student()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        const string body = "Bring your workbook tomorrow.";
        using var post = AuthedJson(teacher, HttpMethod.Post, "/api/Announcements", new { classId, body });
        (await _client.SendAsync(post)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var data = mine.GetProperty("data");
        var items = data.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, n =>
            n.GetProperty("templateKey").GetString() == "class.announcement"
            && n.GetProperty("body").GetString()!.Contains("workbook"));
        Assert.True(data.GetProperty("unreadCount").GetInt32() >= 1);
    }

    [Fact]
    public async Task P030_Session_soon_notification_for_upcoming_occurrence()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        await GenerateOccurrenceStartingSoonAsync(director, classId);

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var items = mine.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, n => n.GetProperty("templateKey").GetString() == "session.soon");
    }

    [Fact]
    public async Task P030_Mark_read_reduces_unread_count()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        using var post = AuthedJson(teacher, HttpMethod.Post, "/api/Announcements", new
        {
            classId,
            body = "Quiz on Monday."
        });
        (await _client.SendAsync(post)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var before = await GetJsonAsync(studentToken, "/api/Notifications/unread-count");
        Assert.True(before.GetProperty("data").GetProperty("unreadCount").GetInt32() >= 1);

        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var firstId = mine.GetProperty("data").GetProperty("items")[0].GetProperty("id").GetInt32();

        using var mark = AuthedJson(studentToken, HttpMethod.Post, $"/api/Notifications/{firstId}/read", new { });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(mark)).StatusCode);

        var after = await GetJsonAsync(studentToken, "/api/Notifications/unread-count");
        Assert.True(after.GetProperty("data").GetProperty("unreadCount").GetInt32()
            < before.GetProperty("data").GetProperty("unreadCount").GetInt32());
    }

    [Fact]
    public async Task P030_User_cannot_mark_another_users_notification()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var outsider = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        using var post = AuthedJson(teacher, HttpMethod.Post, "/api/Announcements", new
        {
            classId,
            body = "Private to enrolled student."
        });
        (await _client.SendAsync(post)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var notificationId = mine.GetProperty("data").GetProperty("items")[0].GetProperty("id").GetInt32();

        var outsiderToken = await LoginAsync(outsider.Email, "Student#12345");
        using var mark = AuthedJson(outsiderToken, HttpMethod.Post, $"/api/Notifications/{notificationId}/read", new { });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(mark)).StatusCode);
    }

    private async Task GenerateOccurrenceStartingSoonAsync(string token, int classId)
    {
        var startUtc = DateTime.UtcNow.AddHours(2);
        var endUtc = startUtc.AddHours(1);
        using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)startUtc.DayOfWeek,
            startTime = startUtc.ToString("HH:mm:ss"),
            endTime = endUtc.ToString("HH:mm:ss")
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 1 });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();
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
            title = $"Ntf {Guid.NewGuid():N}"[..14],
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
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Notify",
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
