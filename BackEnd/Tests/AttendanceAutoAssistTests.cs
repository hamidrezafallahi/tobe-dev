using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class AttendanceAutoAssistTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AttendanceAutoAssistTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P024_Suggestions_from_live_presence_then_teacher_confirm()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");

        var presentStudent = await CreateStudentWithEmailAsync(director);
        var absentStudent = await CreateStudentWithEmailAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, presentStudent.Id);
        await EnrollAsync(director, classId, absentStudent.Id);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open", new { classId, occurrenceId });
        var openRes = await _client.SendAsync(open);
        openRes.EnsureSuccessStatusCode();
        var sessionId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var presentToken = await LoginAsync(presentStudent.Email, "Student#12345");
        using var join = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        join.Headers.Authorization = new AuthenticationHeaderValue("Bearer", presentToken);
        (await _client.SendAsync(join)).EnsureSuccessStatusCode();

        await Task.Delay(TimeSpan.FromSeconds(2));

        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        var suggestions = await GetJsonAsync(teacher, $"/api/Attendance/suggestions?occurrenceId={occurrenceId}");
        var data = suggestions.GetProperty("data");
        Assert.Equal(sessionId, data.GetProperty("liveSessionId").GetInt32());
        var rows = data.GetProperty("rows").EnumerateArray().ToDictionary(
            r => r.GetProperty("studentUserId").GetInt32());

        Assert.Equal("Absent", rows[absentStudent.Id].GetProperty("suggestedStatus").GetString());
        Assert.True(rows[absentStudent.Id].GetProperty("willApply").GetBoolean());

        // Short closed session → Present if joined long enough relative to short threshold; else Late.
        var joinedStatus = rows[presentStudent.Id].GetProperty("suggestedStatus").GetString();
        Assert.True(joinedStatus is "Present" or "Late", $"expected Present|Late, got {joinedStatus}");
        Assert.True(rows[presentStudent.Id].GetProperty("everJoined").GetBoolean());

        using var confirm = AuthedJson(teacher, HttpMethod.Post, "/api/Attendance/confirm-suggestions", new
        {
            occurrenceId
        });
        var confirmRes = await _client.SendAsync(confirm);
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var confirmData = JsonDocument.Parse(await confirmRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(2, confirmData.GetProperty("appliedCount").GetInt32());
        Assert.Equal(0, confirmData.GetProperty("skippedManualCount").GetInt32());

        var roster = await GetJsonAsync(teacher, $"/api/Attendance?occurrenceId={occurrenceId}");
        var rosterRows = roster.GetProperty("data").GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("studentUserId").GetInt32());
        Assert.Equal("Absent", rosterRows[absentStudent.Id].GetProperty("status").GetString());
        Assert.Equal("LiveSessionAuto", rosterRows[absentStudent.Id].GetProperty("source").GetString());
        Assert.Equal(joinedStatus, rosterRows[presentStudent.Id].GetProperty("status").GetString());
        Assert.Equal("LiveSessionAuto", rosterRows[presentStudent.Id].GetProperty("source").GetString());
    }

    [Fact]
    public async Task P024_Confirm_does_not_overwrite_Manual()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentWithEmailAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);

        using var manual = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = student.Id,
            status = "Excused"
        });
        (await _client.SendAsync(manual)).EnsureSuccessStatusCode();

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open", new { classId, occurrenceId });
        var openRes = await _client.SendAsync(open);
        openRes.EnsureSuccessStatusCode();
        var sessionId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();

        var suggestions = await GetJsonAsync(teacher, $"/api/Attendance/suggestions?occurrenceId={occurrenceId}");
        var row = suggestions.GetProperty("data").GetProperty("rows").EnumerateArray().Single();
        Assert.False(row.GetProperty("willApply").GetBoolean());
        Assert.Equal("Manual", row.GetProperty("existingSource").GetString());

        using var confirm = AuthedJson(teacher, HttpMethod.Post, "/api/Attendance/confirm-suggestions", new { occurrenceId });
        var confirmRes = await _client.SendAsync(confirm);
        confirmRes.EnsureSuccessStatusCode();
        var confirmData = JsonDocument.Parse(await confirmRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(0, confirmData.GetProperty("appliedCount").GetInt32());
        Assert.Equal(1, confirmData.GetProperty("skippedManualCount").GetInt32());

        var roster = await GetJsonAsync(teacher, $"/api/Attendance?occurrenceId={occurrenceId}");
        var marked = roster.GetProperty("data").GetProperty("rows")[0];
        Assert.Equal("Excused", marked.GetProperty("status").GetString());
        Assert.Equal("Manual", marked.GetProperty("source").GetString());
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
            title = $"AutoAtt {Guid.NewGuid():N}"[..16],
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

    private async Task<(int Id, string Email)> CreateStudentWithEmailAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Auto",
    lastName = "Attend Student",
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

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object? body)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
