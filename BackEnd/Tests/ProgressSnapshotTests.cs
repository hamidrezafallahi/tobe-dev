using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ProgressSnapshotTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ProgressSnapshotTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P046_Student_sees_attendance_homework_and_quiz_progress()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);
        var studentToken = await LoginAsync(student.Email, "Student#12345");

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

        var assignmentId = await CreateAssignmentAsync(teacher, classId);
        using var submit = AuthedJson(studentToken, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Essay" });
        var submitRes = await _client.SendAsync(submit);
        submitRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var grade = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 8, feedback = "Good" });
        (await _client.SendAsync(grade)).EnsureSuccessStatusCode();

        using var createQuiz = AuthedJson(teacher, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        var quizRes = await _client.SendAsync(createQuiz);
        quizRes.EnsureSuccessStatusCode();
        var quizJson = JsonDocument.Parse(await quizRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var quizId = quizJson.GetProperty("id").GetInt32();
        var questions = quizJson.GetProperty("questions").EnumerateArray().ToList();
        using var attempt = AuthedJson(studentToken, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts",
            new { answers = AllCorrect(questions) });
        (await _client.SendAsync(attempt)).EnsureSuccessStatusCode();

        var mine = await GetJsonAsync(studentToken, "/api/Progress/mine");
        var row = mine.GetProperty("data").EnumerateArray()
            .First(r => r.GetProperty("classId").GetInt32() == classId);
        Assert.Equal("B1", row.GetProperty("level").GetString());
        Assert.Equal(100, row.GetProperty("attendancePercent").GetInt32());
        Assert.Equal(occurrenceIds.Count, row.GetProperty("presentOrExcusedCount").GetInt32());
        Assert.Equal(occurrenceIds.Count, row.GetProperty("occurrenceCount").GetInt32());
        Assert.Equal(1, row.GetProperty("assignmentsCompleted").GetInt32());
        Assert.Equal(1, row.GetProperty("assignmentCount").GetInt32());
        Assert.Equal(80, row.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(1, row.GetProperty("quizzesCompleted").GetInt32());
        Assert.Equal(1, row.GetProperty("quizCount").GetInt32());
        Assert.Equal(100, row.GetProperty("quizPercent").GetInt32());
        Assert.Equal(92, row.GetProperty("finalPercent").GetInt32());
        Assert.Equal(20, row.GetProperty("weights").GetProperty("attendancePercent").GetInt32());
    }

    [Fact]
    public async Task P046_Teacher_cannot_read_student_progress()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Progress/mine");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P046_Other_student_does_not_see_foreign_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var enrolled = await CreateStudentAsync(director);
        var outsider = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, enrolled.Id);

        var outsiderToken = await LoginAsync(outsider.Email, "Student#12345");
        var mine = await GetJsonAsync(outsiderToken, "/api/Progress/mine");
        Assert.DoesNotContain(
            mine.GetProperty("data").EnumerateArray(),
            r => r.GetProperty("classId").GetInt32() == classId);
    }

    private static object PilotQuiz(int classId) => new
    {
        classId,
        title = "Progress check",
        maxScore = 10,
        isPublished = true,
        questions = new object[]
        {
            new
            {
                prompt = "What is the capital of France?",
                type = 0,
                sortOrder = 1,
                choices = new object[]
                {
                    new { text = "Paris", isCorrect = true, sortOrder = 0 },
                    new { text = "London", isCorrect = false, sortOrder = 1 }
                }
            },
            new
            {
                prompt = "The sun rises in the east.",
                type = 1,
                sortOrder = 2,
                choices = new object[]
                {
                    new { text = "True", isCorrect = true, sortOrder = 0 },
                    new { text = "False", isCorrect = false, sortOrder = 1 }
                }
            }
        }
    };

    private static List<object> AllCorrect(List<JsonElement> questions) =>
        questions.Select(q =>
        {
            var prompt = q.GetProperty("prompt").GetString() ?? "";
            var choices = q.GetProperty("choices").EnumerateArray().ToList();
            var correctText = prompt.Contains("capital", StringComparison.OrdinalIgnoreCase)
                ? "Paris"
                : "True";
            var choice = choices.First(c => c.GetProperty("text").GetString() == correctText);
            return (object)new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choice.GetProperty("id").GetInt32()
            };
        }).ToList();

    private async Task<int> CreateAssignmentAsync(string token, int classId)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "Progress hw",
            instructions = "Write.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = true,
            moduleId = (int?)null
        });
        var res = await _client.SendAsync(create);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
        return JsonDocument.Parse(await genRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("occurrences")
            .EnumerateArray()
            .Select(o => o.GetProperty("id").GetInt32())
            .ToList();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Prg {Guid.NewGuid():N}"[..14],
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

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"prg{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Progress",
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
