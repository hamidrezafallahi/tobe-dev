using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ClassAnnouncementTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ClassAnnouncementTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P029_Student_cannot_create_announcement()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = AuthedJson(student, HttpMethod.Post, "/api/Announcements", new
        {
            classId,
            body = "Homework for Thursday."
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P029_Teacher_posts_and_enrolled_student_sees_it()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var outsider = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        const string body = "Class cancelled this Friday.";
        using var post = AuthedJson(teacher, HttpMethod.Post, "/api/Announcements", new { classId, body });
        var postRes = await _client.SendAsync(post);
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);
        var posted = JsonDocument.Parse(await postRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(body, posted.GetProperty("body").GetString());
        Assert.Equal(classId, posted.GetProperty("classId").GetInt32());

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Announcements/mine");
        var items = mine.GetProperty("data").EnumerateArray().ToList();
        Assert.Contains(items, a => a.GetProperty("body").GetString() == body
            && a.GetProperty("classId").GetInt32() == classId);

        var outsiderToken = await LoginAsync(outsider.Email, "Student#12345");
        var otherMine = await GetJsonAsync(outsiderToken, "/api/Announcements/mine");
        Assert.DoesNotContain(
            otherMine.GetProperty("data").EnumerateArray(),
            a => a.GetProperty("classId").GetInt32() == classId);
    }

    [Fact]
    public async Task P029_Other_teacher_cannot_announce_foreign_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var otherEmail = $"tch{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var createTeacher = AuthedJson(director, HttpMethod.Post, "/api/Users", new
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
        (await _client.SendAsync(createTeacher)).EnsureSuccessStatusCode();
        var otherTeacher = await LoginAsync(otherEmail, "Teacher#12345");

        using var post = AuthedJson(otherTeacher, HttpMethod.Post, "/api/Announcements", new
        {
            classId,
            body = "Should not publish."
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(post)).StatusCode);
    }

    [Fact]
    public async Task P029_Staff_can_publish_class_announcement()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var post = AuthedJson(director, HttpMethod.Post, "/api/Announcements", new
        {
            classId,
            body = "Staff notice for this class."
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(post)).StatusCode);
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
            title = $"Ann {Guid.NewGuid():N}"[..14],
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
    firstName = "Announcement",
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
