using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class WaitlistTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public WaitlistTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P019_Cannot_join_waitlist_when_class_not_full()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);

        using var req = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/waitlist", new
        {
            studentUserId = student.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P019_Full_class_waitlist_drop_then_student_accepts_offer()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var first = await CreateStudentAsync(director);
        var second = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId, capacity: 1);

        await EnrollAsync(director, classId, first.Id);
        using var fullEnroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = second.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(fullEnroll)).StatusCode);

        using var joinWaitlist = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/waitlist", new
        {
            studentUserId = second.Id
        });
        (await _client.SendAsync(joinWaitlist)).EnsureSuccessStatusCode();

        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var firstEnrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{firstEnrollmentId}/drop", new { });
        (await _client.SendAsync(drop)).EnsureSuccessStatusCode();

        var waitlist = await GetJsonAsync(director, $"/api/Classes/{classId}/waitlist");
        var offered = waitlist.GetProperty("data").EnumerateArray().First();
        Assert.Equal("Offered", offered.GetProperty("status").GetString());
        Assert.Equal(second.Id, offered.GetProperty("studentUserId").GetInt32());
        var waitlistId = offered.GetProperty("id").GetInt32();

        var secondToken = await LoginAsync(second.Email, "Student#12345");
        using var accept = AuthedJson(secondToken, HttpMethod.Post, $"/api/Waitlist/{waitlistId}/accept", new { });
        var acceptRes = await _client.SendAsync(accept);
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);
        Assert.Equal("Active", JsonDocument.Parse(await acceptRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());

        var after = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments?status=Active");
        Assert.Single(after.GetProperty("data").EnumerateArray());
        Assert.Equal(second.Id, after.GetProperty("data")[0].GetProperty("studentUserId").GetInt32());
    }

    [Fact]
    public async Task P019_Student_sees_offered_waitlist_on_mine()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var first = await CreateStudentAsync(director);
        var second = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId, capacity: 1);
        await EnrollAsync(director, classId, first.Id);

        using var join = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/waitlist", new
        {
            studentUserId = second.Id
        });
        (await _client.SendAsync(join)).EnsureSuccessStatusCode();

        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/drop", new { });
        (await _client.SendAsync(drop)).EnsureSuccessStatusCode();

        var secondToken = await LoginAsync(second.Email, "Student#12345");
        var mine = await GetJsonAsync(secondToken, "/api/Waitlist/mine");
        Assert.Contains(
            mine.GetProperty("data").EnumerateArray(),
            w => w.GetProperty("status").GetString() == "Offered"
                && w.GetProperty("classId").GetInt32() == classId);
    }

    [Fact]
    public async Task P019_Staff_can_cancel_waiting_entry()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var first = await CreateStudentAsync(director);
        var second = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId, capacity: 1);
        await EnrollAsync(director, classId, first.Id);

        using var join = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/waitlist", new
        {
            studentUserId = second.Id
        });
        (await _client.SendAsync(join)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(director, $"/api/Classes/{classId}/waitlist");
        var entryId = list.GetProperty("data")[0].GetProperty("id").GetInt32();

        using var cancel = AuthedJson(director, HttpMethod.Post, $"/api/Waitlist/{entryId}/cancel", new { });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(cancel)).StatusCode);

        var after = await GetJsonAsync(director, $"/api/Classes/{classId}/waitlist");
        Assert.DoesNotContain(
            after.GetProperty("data").EnumerateArray(),
            w => w.GetProperty("id").GetInt32() == entryId);
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int capacity = 10)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Wl {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity,
            courseId = (await GetJsonAsync(token, "/api/Courses")).GetProperty("data")[0].GetProperty("id").GetInt32(),
            plannedSessionCount = 12,
            sessionDurationMinutes = 90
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
    firstName = "Waitlist",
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
