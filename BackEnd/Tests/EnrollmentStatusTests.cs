using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class EnrollmentStatusTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public EnrollmentStatusTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P017_Default_enroll_is_Active_with_audit()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = studentId
        });
        var enrollRes = await _client.SendAsync(enroll);
        Assert.Equal(HttpStatusCode.OK, enrollRes.StatusCode);
        var data = JsonDocument.Parse(await enrollRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Active", data.GetProperty("status").GetString());
        var enrollmentId = data.GetProperty("id").GetInt32();

        var audit = await GetJsonAsync(director, $"/api/Classes/enrollments/{enrollmentId}/audit");
        Assert.True(audit.GetProperty("data").GetArrayLength() >= 1);
        Assert.Equal("Active", audit.GetProperty("data")[0].GetProperty("toStatus").GetString());
    }

    [Fact]
    public async Task P017_PendingPayment_activate_drop_and_forbidden_transitions()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = studentId,
            asPendingPayment = true
        });
        var enrollRes = await _client.SendAsync(enroll);
        Assert.Equal(HttpStatusCode.OK, enrollRes.StatusCode);
        var pending = JsonDocument.Parse(await enrollRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("PendingPayment", pending.GetProperty("status").GetString());
        var enrollmentId = pending.GetProperty("id").GetInt32();

        using var activate = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/activate", new
        {
            note = "Staff activated without payment"
        });
        var activated = await _client.SendAsync(activate);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.Equal("Active", JsonDocument.Parse(await activated.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());

        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/drop", new
        {
            note = "Left class"
        });
        var dropped = await _client.SendAsync(drop);
        Assert.Equal(HttpStatusCode.OK, dropped.StatusCode);
        Assert.Equal("Dropped", JsonDocument.Parse(await dropped.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());

        using var reactivate = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/activate", new { note = "nope" });
        var bad = await _client.SendAsync(reactivate);
        Assert.Equal(HttpStatusCode.Conflict, bad.StatusCode);

        var audit = await GetJsonAsync(director, $"/api/Classes/enrollments/{enrollmentId}/audit");
        Assert.True(audit.GetProperty("data").GetArrayLength() >= 3);
    }

    [Fact]
    public async Task P017_PendingPayment_does_not_count_toward_capacity_until_Active()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 1);

        var pendingStudent = await CreateStudentAsync(director);
        using var pendingEnroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = pendingStudent,
            asPendingPayment = true
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(pendingEnroll)).StatusCode);

        var activeStudent = await CreateStudentAsync(director);
        using var activeEnroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = activeStudent
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(activeEnroll)).StatusCode);

        var blockedStudent = await CreateStudentAsync(director);
        using var blocked = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = blockedStudent
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(blocked)).StatusCode);

        var list = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments?status=PendingPayment");
        Assert.Equal(1, list.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task P017_Dropped_student_cannot_join_live_session()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var (studentId, studentEmail) = await CreateStudentWithEmailAsync(director);
        var classId = await CreateClassAsync(director, teacherId);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId });
        var enrollRes = await _client.SendAsync(enroll);
        enrollRes.EnsureSuccessStatusCode();
        var enrollmentId = JsonDocument.Parse(await enrollRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);

        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/drop", new { note = "out" });
        (await _client.SendAsync(drop)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(studentEmail, "Student#12345");
        using var join = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        join.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var joinRes = await _client.SendAsync(join);
        Assert.Equal(HttpStatusCode.Forbidden, joinRes.StatusCode);
    }

    [Fact]
    public async Task P017_Suspend_then_resume()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId });
        var enrollmentId = JsonDocument.Parse(await (await _client.SendAsync(enroll)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var suspend = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/suspend", new { note = "pause" });
        Assert.Equal("Suspended", JsonDocument.Parse(await (await _client.SendAsync(suspend)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());

        using var resume = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{enrollmentId}/resume", new { note = "back" });
        Assert.Equal("Active", JsonDocument.Parse(await (await _client.SendAsync(resume)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int capacity = 10)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Enroll {Guid.NewGuid():N}"[..16],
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
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var (id, _) = await CreateStudentWithEmailAsync(token);
        return id;
    }

    private async Task<(int Id, string Email)> CreateStudentWithEmailAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Status",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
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

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object? body)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
