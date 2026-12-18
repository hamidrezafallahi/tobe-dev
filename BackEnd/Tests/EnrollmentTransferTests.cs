using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class EnrollmentTransferTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public EnrollmentTransferTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P020_Student_cannot_transfer()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        var enrollmentId = await EnrollAsync(director, classId, studentId);
        var targetClassId = await CreateClassAsync(director, teacherId, "Target B1");

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = AuthedJson(student, HttpMethod.Post,
            $"/api/Classes/enrollments/{enrollmentId}/transfer",
            new { targetClassId });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P020_Transfer_sets_TransferredOut_and_creates_Active_in_target()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var sourceClassId = await CreateClassAsync(director, teacherId, "Source B1");
        var targetClassId = await CreateClassAsync(director, teacherId, "Target B1");
        var enrollmentId = await EnrollAsync(director, sourceClassId, studentId);

        using var transfer = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{enrollmentId}/transfer",
            new { targetClassId = targetClassId, note = "Moved for schedule" });
        var res = await _client.SendAsync(transfer);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("TransferredOut", data.GetProperty("fromEnrollment").GetProperty("status").GetString());
        Assert.Equal(sourceClassId, data.GetProperty("fromEnrollment").GetProperty("classId").GetInt32());
        Assert.Equal("Active", data.GetProperty("toEnrollment").GetProperty("status").GetString());
        Assert.Equal(targetClassId, data.GetProperty("toEnrollment").GetProperty("classId").GetInt32());
        Assert.Equal(studentId, data.GetProperty("toEnrollment").GetProperty("studentUserId").GetInt32());

        var sourceAudit = await GetJsonAsync(director, $"/api/Classes/enrollments/{enrollmentId}/audit");
        var latestSource = sourceAudit.GetProperty("data")[0];
        Assert.Equal("TransferredOut", latestSource.GetProperty("toStatus").GetString());

        var targetEnrollmentId = data.GetProperty("toEnrollment").GetProperty("id").GetInt32();
        var targetAudit = await GetJsonAsync(director, $"/api/Classes/enrollments/{targetEnrollmentId}/audit");
        Assert.Equal("Active", targetAudit.GetProperty("data")[0].GetProperty("toStatus").GetString());
    }

    [Fact]
    public async Task P020_Cannot_transfer_to_full_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var sourceClassId = await CreateClassAsync(director, teacherId, capacity: 10);
        var targetClassId = await CreateClassAsync(director, teacherId, capacity: 1);
        var movingStudent = await CreateStudentAsync(director);
        var occupant = await CreateStudentAsync(director);
        await EnrollAsync(director, targetClassId, occupant);
        var enrollmentId = await EnrollAsync(director, sourceClassId, movingStudent);

        using var transfer = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{enrollmentId}/transfer",
            new { targetClassId = targetClassId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(transfer)).StatusCode);
    }

    [Fact]
    public async Task P020_Cannot_transfer_non_active_enrollment()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var sourceClassId = await CreateClassAsync(director, teacherId);
        var targetClassId = await CreateClassAsync(director, teacherId, "Other");
        var enrollmentId = await EnrollPendingAsync(director, sourceClassId, studentId);

        using var transfer = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{enrollmentId}/transfer",
            new { targetClassId = targetClassId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(transfer)).StatusCode);
    }

    [Fact]
    public async Task P020_Transfer_frees_source_seat_for_waitlist_offer()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var sourceClassId = await CreateClassAsync(director, teacherId, capacity: 1);
        var targetClassId = await CreateClassAsync(director, teacherId, capacity: 10);
        var activeStudent = await CreateStudentAsync(director);
        var waitingStudent = await CreateStudentAsync(director);
        var enrollmentId = await EnrollAsync(director, sourceClassId, activeStudent);

        using var join = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{sourceClassId}/waitlist", new
        {
            studentUserId = waitingStudent
        });
        (await _client.SendAsync(join)).EnsureSuccessStatusCode();

        using var transfer = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{enrollmentId}/transfer",
            new { targetClassId = targetClassId });
        (await _client.SendAsync(transfer)).EnsureSuccessStatusCode();

        var waitlist = await GetJsonAsync(director, $"/api/Classes/{sourceClassId}/waitlist");
        var offered = waitlist.GetProperty("data").EnumerateArray()
            .First(w => w.GetProperty("studentUserId").GetInt32() == waitingStudent);
        Assert.Equal("Offered", offered.GetProperty("status").GetString());
    }

    private async Task<int> EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        var res = await _client.SendAsync(enroll);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> EnrollPendingAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId,
            asPendingPayment = true
        });
        var res = await _client.SendAsync(enroll);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, string? title = null, int capacity = 10)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = title ?? $"Tr {Guid.NewGuid():N}"[..14],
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Transfer",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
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
