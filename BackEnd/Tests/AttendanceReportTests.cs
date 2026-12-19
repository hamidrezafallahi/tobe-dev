using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class AttendanceReportTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AttendanceReportTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P025_Staff_report_table_and_csv_download()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = studentId,
            status = "Present"
        });
        (await _client.SendAsync(mark)).EnsureSuccessStatusCode();

        var report = await GetJsonAsync(director, $"/api/Attendance/report?classId={classId}");
        var data = report.GetProperty("data");
        Assert.Equal(classId, data.GetProperty("classId").GetInt32());
        Assert.True(data.GetProperty("occurrenceCount").GetInt32() >= 1);
        Assert.Equal(1, data.GetProperty("studentCount").GetInt32());
        var rows = data.GetProperty("rows").EnumerateArray().ToList();
        Assert.Contains(rows, r =>
            r.GetProperty("studentUserId").GetInt32() == studentId
            && r.GetProperty("status").GetString() == "Present");

        using var csvReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Attendance/report.csv?classId={classId}");
        csvReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var csvRes = await _client.SendAsync(csvReq);
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        Assert.Contains("text/csv", csvRes.Content.Headers.ContentType?.MediaType ?? "");
        Assert.Contains("attendance-class-", csvRes.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "");

        var csv = Encoding.UTF8.GetString(await csvRes.Content.ReadAsByteArrayAsync());
        Assert.Contains("ClassId,ClassTitle,OccurrenceId", csv);
        Assert.Contains("Present", csv);
        Assert.Contains(studentId.ToString(), csv);
    }

    [Fact]
    public async Task P025_Teacher_and_Student_cannot_download_report()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        await GenerateOneOccurrenceAsync(director, classId);

        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var teacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Attendance/report?classId={classId}");
        teacherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherReq)).StatusCode);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var studentReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Attendance/report.csv?classId={classId}");
        studentReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(studentReq)).StatusCode);
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> GenerateOneOccurrenceAsync(string token, int classId)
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
        return JsonDocument.Parse(await genRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("occurrences")[0].GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Rpt {Guid.NewGuid():N}"[..14],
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Report",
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
