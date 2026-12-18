using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class AttendanceManualTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AttendanceManualTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P023_Student_cannot_mark_or_list_attendance()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var list = new HttpRequestMessage(HttpMethod.Get, $"/api/Attendance?occurrenceId={occurrenceId}");
        list.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(list)).StatusCode);

        using var mark = AuthedJson(student, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = studentId,
            status = "Present"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(mark)).StatusCode);
    }

    [Fact]
    public async Task P023_Teacher_marks_Present_Late_Absent_Excused_and_upserts()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        foreach (var status in new[] { "Present", "Late", "Absent", "Excused" })
        {
            using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
            {
                occurrenceId,
                studentUserId = studentId,
                status
            });
            var res = await _client.SendAsync(mark);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal(status, data.GetProperty("status").GetString());
            Assert.Equal("Manual", data.GetProperty("source").GetString());
        }

        var roster = await GetJsonAsync(teacher, $"/api/Attendance?occurrenceId={occurrenceId}");
        var rows = roster.GetProperty("data").GetProperty("rows").EnumerateArray().ToList();
        Assert.Single(rows);
        Assert.Equal("Excused", rows[0].GetProperty("status").GetString());
        Assert.Equal(studentId, rows[0].GetProperty("studentUserId").GetInt32());
    }

    [Fact]
    public async Task P023_Non_active_enrollment_cannot_be_marked()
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
        enrollRes.EnsureSuccessStatusCode();

        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        using var mark = AuthedJson(director, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = studentId,
            status = "Present"
        });
        var res = await _client.SendAsync(mark);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task P023_Other_teacher_cannot_mark_foreign_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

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

        using var mark = AuthedJson(otherTeacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = studentId,
            status = "Present"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(mark)).StatusCode);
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
            title = $"Att {Guid.NewGuid():N}"[..14],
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
    firstName = "Attendance",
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
