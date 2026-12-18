using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P086 — Attendance certificate based on Present+Excused %; PDF + serial.</summary>
public class AttendanceCertificateTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AttendanceCertificateTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P086_Eligible_student_gets_serial_and_pdf()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, studentId);

        var occurrenceIds = await GenerateOccurrencesAsync(director, classId);
        Assert.True(occurrenceIds.Count >= 1);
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

        var eligibility = await GetJsonAsync(director, $"/api/Certificates/eligibility?classId={classId}");
        var row = eligibility.GetProperty("data").EnumerateArray()
            .First(r => r.GetProperty("enrollmentId").GetInt32() == enrollmentId);
        Assert.True(row.GetProperty("eligible").GetBoolean());
        Assert.Equal(100, row.GetProperty("attendancePercent").GetInt32());

        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Certificates/attendance",
            new { enrollmentId });
        var issueRes = await _client.SendAsync(issue);
        issueRes.EnsureSuccessStatusCode();
        var cert = JsonDocument.Parse(await issueRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var certId = cert.GetProperty("id").GetInt32();
        var serial = cert.GetProperty("serialNumber").GetString()!;
        Assert.StartsWith("ATT-", serial);
        Assert.Equal("Attendance", cert.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(cert.GetProperty("payloadHash").GetString()));
        Assert.Contains(serial, cert.GetProperty("pdfPath").GetString());

        using var pdfReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Certificates/{certId}/certificate.pdf");
        pdfReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var pdfRes = await _client.SendAsync(pdfReq);
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        Assert.Equal("application/pdf", pdfRes.Content.Headers.ContentType?.MediaType);
        var bytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal(0x25, bytes[0]); // %PDF
        Assert.Equal((byte)'P', bytes[1]);

        using var dup = AuthedJson(director, HttpMethod.Post, "/api/Certificates/attendance",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(dup)).StatusCode);
    }

    [Fact]
    public async Task P086_Below_threshold_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, studentId);

        var occurrenceIds = await GenerateOccurrencesAsync(director, classId);
        Assert.True(occurrenceIds.Count >= 2);
        // Mark only first as Present → below 80% if >= 2 occurrences, or mark none if we need fail
        using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId = occurrenceIds[0],
            studentUserId = studentId,
            status = "Present"
        });
        (await _client.SendAsync(mark)).EnsureSuccessStatusCode();
        // Leave others unmarked (= absent for percent) — percent = 1/N * 100
        // If N==1 from generate, force a second mark as Absent on another?
        // GenerateOccurrences returns all generated; with weeksAhead=4 we get multiple.

        var pct = 100.0 * 1 / occurrenceIds.Count;
        Assert.True(pct < 80, $"expected below 80 but got {pct} with {occurrenceIds.Count} occurrences");

        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Certificates/attendance",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(issue)).StatusCode);
    }

    [Fact]
    public async Task P086_Teacher_cannot_issue()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, studentId);

        using var issue = AuthedJson(teacher, HttpMethod.Post, "/api/Certificates/attendance",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(issue)).StatusCode);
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
        var genRes = await _client.SendAsync(gen);
        genRes.EnsureSuccessStatusCode();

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
        var email = $"cert{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Cert",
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
            title = $"Cert {Guid.NewGuid():N}"[..14],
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
