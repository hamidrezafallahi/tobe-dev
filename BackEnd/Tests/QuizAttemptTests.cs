using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class QuizAttemptTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public QuizAttemptTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P040_Teacher_creates_mcq_and_true_false_quiz()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal("Week 1 check", created.GetProperty("title").GetString());
        Assert.Equal(10, created.GetProperty("maxScore").GetInt32());
        Assert.Equal(2, created.GetProperty("questions").GetArrayLength());

        var list = await GetJsonAsync(teacher, $"/api/Quizzes?classId={classId}");
        Assert.Single(list.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task P040_Student_submits_and_receives_system_score()
    {
        var (student, quizId, questions) = await CreateEnrolledPilotAsync();

        var answers = questions.Select(q =>
        {
            var prompt = q.GetProperty("prompt").GetString() ?? "";
            var choices = q.GetProperty("choices").EnumerateArray().ToList();
            var correctText = prompt.Contains("capital", StringComparison.OrdinalIgnoreCase)
                ? "Paris"
                : "True";
            var choice = choices.First(c => c.GetProperty("text").GetString() == correctText);
            return new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choice.GetProperty("id").GetInt32()
            };
        }).ToList();

        using var submit = AuthedJson(student, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new { answers });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(10, data.GetProperty("score").GetInt32());
        Assert.Equal(2, data.GetProperty("correctCount").GetInt32());
        Assert.Equal(2, data.GetProperty("totalQuestions").GetInt32());
        Assert.NotNull(data.GetProperty("completedAt").GetString());

        var mine = await GetJsonAsync(student, $"/api/Quizzes/{quizId}/attempts/mine");
        Assert.True(mine.GetProperty("data").GetProperty("exists").GetBoolean());
        Assert.Equal(10, mine.GetProperty("data").GetProperty("attempt").GetProperty("score").GetInt32());
    }

    [Fact]
    public async Task P040_Student_cannot_see_correct_flags_on_questions()
    {
        var (student, quizId, _) = await CreateEnrolledPilotAsync();
        var detail = await GetJsonAsync(student, $"/api/Quizzes/{quizId}");
        var json = detail.GetProperty("data").ToString();
        Assert.DoesNotContain("isCorrect", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task P040_Student_cannot_create_quiz()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");

        using var req = AuthedJson(student, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P040_Second_attempt_is_rejected()
    {
        var (student, quizId, questions) = await CreateEnrolledPilotAsync();
        var answers = AllCorrect(questions);

        using var first = AuthedJson(student, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new { answers });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();

        using var second = AuthedJson(student, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new { answers });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(second)).StatusCode);
    }

    [Fact]
    public async Task P040_Other_teacher_cannot_create_quiz()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var otherEmail = $"qch{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var createUser = AuthedJson(director, HttpMethod.Post, "/api/Users", new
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
        (await _client.SendAsync(createUser)).EnsureSuccessStatusCode();
        var otherTeacher = await LoginAsync(otherEmail, "Teacher#12345");

        using var create = AuthedJson(otherTeacher, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(create)).StatusCode);
    }

    [Fact]
    public async Task P040_Partial_score_is_scaled_to_max()
    {
        var (student, quizId, questions) = await CreateEnrolledPilotAsync();
        var answers = questions.Select(q =>
        {
            var prompt = q.GetProperty("prompt").GetString() ?? "";
            var choices = q.GetProperty("choices").EnumerateArray().ToList();
            var text = prompt.Contains("capital", StringComparison.OrdinalIgnoreCase)
                ? "London"
                : "True";
            var choice = choices.First(c => c.GetProperty("text").GetString() == text);
            return new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choice.GetProperty("id").GetInt32()
            };
        }).ToList();

        using var submit = AuthedJson(student, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new { answers });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(5, data.GetProperty("score").GetInt32());
        Assert.Equal(1, data.GetProperty("correctCount").GetInt32());
    }

    private async Task<(string StudentToken, int QuizId, List<JsonElement> Questions)> CreateEnrolledPilotAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        var createRes = await _client.SendAsync(create);
        createRes.EnsureSuccessStatusCode();
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var quizId = created.GetProperty("id").GetInt32();
        var questions = created.GetProperty("questions").EnumerateArray().ToList();
        return (student, quizId, questions);
    }

    private static object PilotQuiz(int classId) => new
    {
        classId,
        title = "Week 1 check",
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
                    new { text = "London", isCorrect = false, sortOrder = 1 },
                    new { text = "Berlin", isCorrect = false, sortOrder = 2 }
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
            title = $"Qz {Guid.NewGuid():N}"[..14],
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
