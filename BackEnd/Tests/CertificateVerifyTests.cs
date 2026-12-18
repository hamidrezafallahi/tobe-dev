using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P088 — public certificate verify page/API by serial code (limited fields).</summary>
public class CertificateVerifyTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CertificateVerifyTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P088_Anonymous_can_verify_valid_serial()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, studentId);

        var occurrenceIds = await GenerateOccurrencesAsync(director, classId);
        foreach (var occurrenceId in occurrenceIds)
        {
            using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
            {
                occurrenceId,
                studentUserId = studentId,
                status = "Present"
            });
            (await _client.SendAsync(mark)).EnsureSuccessStatusCode();
        }

        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Certificates/attendance",
            new { enrollmentId });
        var issueRes = await _client.SendAsync(issue);
        issueRes.EnsureSuccessStatusCode();
        var cert = JsonDocument.Parse(await issueRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var serial = cert.GetProperty("serialNumber").GetString()!;
        var hash = cert.GetProperty("payloadHash").GetString()!;

        using var anonReq = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Certificates/verify?serial={Uri.EscapeDataString(serial)}");
        var anonRes = await _client.SendAsync(anonReq);
        Assert.Equal(HttpStatusCode.OK, anonRes.StatusCode);
        var data = JsonDocument.Parse(await anonRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.True(data.GetProperty("valid").GetBoolean());
        Assert.Equal(serial, data.GetProperty("serialNumber").GetString());
        Assert.Equal("Attendance", data.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("studentName").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("classTitle").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("payloadFingerprint").GetString()));
        Assert.Equal(JsonValueKind.Null, data.GetProperty("hashMatches").ValueKind);

        using var hashReq = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Certificates/verify?serial={Uri.EscapeDataString(serial)}&hash={Uri.EscapeDataString(hash)}");
        var hashRes = await _client.SendAsync(hashReq);
        hashRes.EnsureSuccessStatusCode();
        Assert.True(JsonDocument.Parse(await hashRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("hashMatches").GetBoolean());

        using var badHash = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Certificates/verify?serial={Uri.EscapeDataString(serial)}&hash=deadbeef");
        var badRes = await _client.SendAsync(badHash);
        badRes.EnsureSuccessStatusCode();
        Assert.False(JsonDocument.Parse(await badRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("hashMatches").GetBoolean());
    }

    [Fact]
    public async Task P088_Unknown_serial_returns_not_found()
    {
        using var req = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/Certificates/verify?serial=ATT-20990101-DEADBEEF");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(req)).StatusCode);
    }

    private async Task<List<int>> GenerateOccurrencesAsync(string token, int classId)
    {
        var slot = TestOccurrenceHelper.NextScheduleSlot();
        using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = slot.DayOfWeek,
            startTime = slot.StartTime,
            endTime = slot.EndTime
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(token, $"/api/Occurrences?classId={classId}");
        return list.GetProperty("data").EnumerateArray()
            .Select(o => o.GetProperty("id").GetInt32())
            .ToList();
    }

    private async Task<int> FindEnrollmentIdAsync(string token, int classId, int studentUserId)
    {
        var json = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        return json.GetProperty("data").EnumerateArray()
            .First(e => e.GetProperty("studentUserId").GetInt32() == studentUserId)
            .GetProperty("id").GetInt32();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"vrf{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Verify",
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Vrf {Guid.NewGuid():N}"[..14],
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
