using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P032 Gate B — pilot term enroll + attend without Excel (API path).</summary>
public class GateBIntegrationTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GateBIntegrationTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P032_Pilot_term_enroll_and_attend_without_excel()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");

        var termId = await CreateOpenTermAsync(director);
        var classId = await CreateClassInTermAsync(director, teacherId, termId, capacity: 10);

        var activeStudent = await CreateStudentAsync(director);
        var pendingStudent = await CreateStudentAsync(director);
        var thirdStudent = await CreateStudentAsync(director);

        await EnrollAsync(director, classId, activeStudent);
        var pendingEnrollmentId = await EnrollPendingAsync(director, classId, pendingStudent);
        using var activate = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{pendingEnrollmentId}/activate", new { note = "Gate B pilot" });
        (await _client.SendAsync(activate)).EnsureSuccessStatusCode();
        await EnrollAsync(director, classId, thirdStudent);

        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments?status=Active");
        Assert.Equal(3, enrollments.GetProperty("data").GetArrayLength());

        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        using var markPresent = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = activeStudent,
            status = "Present"
        });
        (await _client.SendAsync(markPresent)).EnsureSuccessStatusCode();

        using var markLate = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = pendingStudent,
            status = "Late"
        });
        (await _client.SendAsync(markLate)).EnsureSuccessStatusCode();

        using var markAbsent = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = thirdStudent,
            status = "Absent"
        });
        (await _client.SendAsync(markAbsent)).EnsureSuccessStatusCode();

        var report = await GetJsonAsync(director, $"/api/Attendance/report?classId={classId}");
        var rows = report.GetProperty("data").GetProperty("rows").EnumerateArray()
            .Where(r => r.GetProperty("occurrenceId").GetInt32() == occurrenceId)
            .ToList();
        Assert.Equal(3, rows.Count);
        Assert.Contains(rows, r => r.GetProperty("status").GetString() == "Present");
        Assert.Contains(rows, r => r.GetProperty("status").GetString() == "Late");
        Assert.Contains(rows, r => r.GetProperty("status").GetString() == "Absent");

        using var csvReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Attendance/report.csv?classId={classId}");
        csvReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var csvRes = await _client.SendAsync(csvReq);
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        var csv = Encoding.UTF8.GetString(await csvRes.Content.ReadAsByteArrayAsync());
        Assert.Contains("Present", csv);
        Assert.Contains("Late", csv);
        Assert.Contains("Absent", csv);
        Assert.DoesNotContain(".xlsx", csv, StringComparison.OrdinalIgnoreCase);

        var term = await GetJsonAsync(director, $"/api/Terms/{termId}");
        Assert.Equal("Open", term.GetProperty("data").GetProperty("status").GetString());
    }

    private async Task<int> CreateOpenTermAsync(string token)
    {
        var code = $"GB{Guid.NewGuid():N}"[..10];
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = "Gate B Pilot Term",
            code,
            startDate = "2026-09-01",
            endDate = "2026-12-31"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassInTermAsync(string token, int teacherUserId, int termId, int capacity)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"GateB {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> GenerateOneOccurrenceAsync(string token, int classId)
    {
        var startUtc = DateTime.UtcNow.AddDays(1);
        var endUtc = startUtc.AddHours(1);
        using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)startUtc.DayOfWeek,
            startTime = startUtc.ToString("HH:mm:ss"),
            endTime = endUtc.ToString("HH:mm:ss")
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(token, $"/api/Occurrences?classId={classId}");
        return list.GetProperty("data")[0].GetProperty("id").GetInt32();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"gb{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Gate",
    lastName = "B Student",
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
