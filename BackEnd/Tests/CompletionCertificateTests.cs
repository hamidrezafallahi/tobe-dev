using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P087 — Completion certificate: Completed + attendance + final grade; PDF + serial.</summary>
public class CompletionCertificateTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CompletionCertificateTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P087_Completed_eligible_student_gets_cmp_serial_and_pdf()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, student.Id);

        var occurrenceIds = await GenerateOccurrencesAsync(director, classId);
        Assert.True(occurrenceIds.Count >= 1);
        foreach (var occurrenceId in occurrenceIds)
        {
            using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
            {
                occurrenceId,
                studentUserId = student.Id,
                status = "Present"
            });
            (await _client.SendAsync(mark)).EnsureSuccessStatusCode();
        }

        await SeedFullHomeworkGradeAsync(teacher, student.Token, classId);

        using (var weights = AuthedJson(director, HttpMethod.Put, "/api/Gradebook/weights", new
               {
                   classId,
                   attendancePercent = 20,
                   homeworkPercent = 80,
                   quizzesPercent = 0
               }))
        {
            (await _client.SendAsync(weights)).EnsureSuccessStatusCode();
        }

        using (var complete = AuthedJson(director, HttpMethod.Post,
                   $"/api/Classes/enrollments/{enrollmentId}/complete", new { }))
        {
            (await _client.SendAsync(complete)).EnsureSuccessStatusCode();
        }

        var eligibility = await GetJsonAsync(director, $"/api/Certificates/completion-eligibility?classId={classId}");
        var row = eligibility.GetProperty("data").EnumerateArray()
            .First(r => r.GetProperty("enrollmentId").GetInt32() == enrollmentId);
        Assert.True(row.GetProperty("eligible").GetBoolean());
        Assert.True(row.GetProperty("enrollmentCompleted").GetBoolean());
        Assert.True(row.GetProperty("attendanceMet").GetBoolean());
        Assert.True(row.GetProperty("finalGradeMet").GetBoolean());
        Assert.True(row.GetProperty("finalPercent").GetInt32() >= 70);

        // The gradebook's certificate column (the only issue button in the UI) joins on its rows,
        // so a completed enrollment has to stay listed there.
        var book = await GetJsonAsync(director, $"/api/Gradebook?classId={classId}");
        var bookRow = book.GetProperty("data").GetProperty("rows").EnumerateArray()
            .Single(r => r.GetProperty("studentUserId").GetInt32() == student.Id);
        Assert.Equal("Completed", bookRow.GetProperty("enrollmentStatus").GetString());

        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Certificates/completion",
            new { enrollmentId });
        var issueRes = await _client.SendAsync(issue);
        issueRes.EnsureSuccessStatusCode();
        var cert = JsonDocument.Parse(await issueRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var certId = cert.GetProperty("id").GetInt32();
        var serial = cert.GetProperty("serialNumber").GetString()!;
        Assert.StartsWith("CMP-", serial);
        Assert.Equal("Completion", cert.GetProperty("type").GetString());
        Assert.True(cert.GetProperty("finalPercent").GetInt32() >= 70);
        Assert.Equal(70, cert.GetProperty("requiredFinalPercent").GetInt32());

        using var pdfReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Certificates/{certId}/certificate.pdf");
        pdfReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var pdfRes = await _client.SendAsync(pdfReq);
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        var bytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal(0x25, bytes[0]);

        using var dup = AuthedJson(director, HttpMethod.Post, "/api/Certificates/completion",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(dup)).StatusCode);
    }

    [Fact]
    public async Task P087_Active_enrollment_is_rejected_even_with_high_grades()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, student.Id);

        var occurrenceIds = await GenerateOccurrencesAsync(director, classId);
        foreach (var occurrenceId in occurrenceIds)
        {
            using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
            {
                occurrenceId,
                studentUserId = student.Id,
                status = "Present"
            });
            (await _client.SendAsync(mark)).EnsureSuccessStatusCode();
        }

        await SeedFullHomeworkGradeAsync(teacher, student.Token, classId);

        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Certificates/completion",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(issue)).StatusCode);

        var eligibility = await GetJsonAsync(director, $"/api/Certificates/completion-eligibility?classId={classId}");
        var row = eligibility.GetProperty("data").EnumerateArray()
            .First(r => r.GetProperty("enrollmentId").GetInt32() == enrollmentId);
        Assert.False(row.GetProperty("eligible").GetBoolean());
        Assert.False(row.GetProperty("enrollmentCompleted").GetBoolean());
    }

    [Fact]
    public async Task P087_Teacher_cannot_issue_completion()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        var enrollmentId = await FindEnrollmentIdAsync(director, classId, student.Id);

        using var issue = AuthedJson(teacher, HttpMethod.Post, "/api/Certificates/completion",
            new { enrollmentId });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(issue)).StatusCode);
    }

    private async Task SeedFullHomeworkGradeAsync(string teacherToken, string studentToken, int classId)
    {
        using var create = AuthedJson(teacherToken, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P087 work",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = true,
            moduleId = (int?)null
        });
        var createRes = await _client.SendAsync(create);
        createRes.EnsureSuccessStatusCode();
        var assignmentId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var submit = AuthedJson(studentToken, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Completion essay" });
        var submitRes = await _client.SendAsync(submit);
        submitRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var grade = AuthedJson(teacherToken, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 10, feedback = "Excellent" });
        (await _client.SendAsync(grade)).EnsureSuccessStatusCode();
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

    private async Task<(int Id, string Token)> CreateStudentAsync(string token)
    {
        var email = $"cmp{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Cmp",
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
        var studentToken = await LoginAsync(email, "Student#12345");
        return (id, studentToken);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Cmp {Guid.NewGuid():N}"[..14],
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
