using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P052 Gate C — one class with module + assignment/grade + quiz + gradebook.</summary>
public class GateCIntegrationTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GateCIntegrationTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P052_Complete_class_with_module_assignment_quiz_and_gradebook()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        var moduleId = await CreateModuleAsync(teacher, classId, "Week 1");
        using var publish = AuthedJson(teacher, HttpMethod.Put, $"/api/Modules/{moduleId}", new
        {
            title = "Week 1",
            isPublished = true
        });
        (await _client.SendAsync(publish)).EnsureSuccessStatusCode();
        var libraryId = await CreateLibraryItemAsync(teacher, "Reading pack", "/files/week1.pdf");
        using var link = AuthedJson(teacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/library", new
        {
            libraryItemId = libraryId
        });
        (await _client.SendAsync(link)).EnsureSuccessStatusCode();

        var path = await GetJsonAsync(studentToken, $"/api/Modules/learning-path?classId={classId}");
        var modules = path.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(modules);
        Assert.Equal("Week 1", modules[0].GetProperty("title").GetString());
        Assert.Single(modules[0].GetProperty("items").EnumerateArray());

        using var createHw = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "Week 1 essay",
            instructions = "Write 150 words.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = false,
            moduleId
        });
        var hwRes = await _client.SendAsync(createHw);
        hwRes.EnsureSuccessStatusCode();
        var assignmentId = JsonDocument.Parse(await hwRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var submit = AuthedJson(studentToken, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submission/submit",
            new { bodyText = "Gate C essay body." });
        var submitRes = await _client.SendAsync(submit);
        submitRes.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var grade = AuthedJson(teacher, HttpMethod.Post,
            $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
            new { score = 10, feedback = "Complete." });
        (await _client.SendAsync(grade)).EnsureSuccessStatusCode();

        var mine = await GetJsonAsync(studentToken, $"/api/Assignments/{assignmentId}/submission");
        var graded = mine.GetProperty("data").GetProperty("submission");
        Assert.Equal(10, graded.GetProperty("score").GetInt32());
        Assert.Equal(2, graded.GetProperty("status").GetInt32());

        using var createQuiz = AuthedJson(teacher, HttpMethod.Post, "/api/Quizzes", PilotQuiz(classId));
        var quizRes = await _client.SendAsync(createQuiz);
        quizRes.EnsureSuccessStatusCode();
        var quizJson = JsonDocument.Parse(await quizRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var quizId = quizJson.GetProperty("id").GetInt32();
        var questions = quizJson.GetProperty("questions").EnumerateArray().ToList();

        using var attempt = AuthedJson(studentToken, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new
        {
            answers = AllCorrect(questions)
        });
        var attemptRes = await _client.SendAsync(attempt);
        attemptRes.EnsureSuccessStatusCode();
        Assert.Equal(10, JsonDocument.Parse(await attemptRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("score").GetInt32());

        var book = await GetJsonAsync(teacher, $"/api/Gradebook?classId={classId}");
        var row = book.GetProperty("data").GetProperty("rows").EnumerateArray()
            .First(r => r.GetProperty("studentUserId").GetInt32() == student.Id);
        Assert.Equal(100, row.GetProperty("homeworkPercent").GetInt32());
        Assert.Equal(100, row.GetProperty("quizPercent").GetInt32());
        Assert.Equal(80, row.GetProperty("finalPercent").GetInt32());
        Assert.Equal(1, row.GetProperty("gradedAssignmentCount").GetInt32());
        Assert.Equal(1, row.GetProperty("completedQuizCount").GetInt32());
    }

    private static object PilotQuiz(int classId) => new
    {
        classId,
        title = "Gate C quiz",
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

    private async Task<int> CreateLibraryItemAsync(string token, string title, string filePath)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "Gate C",
            mediaType = 0,
            filePath,
            mimeType = "application/pdf"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateModuleAsync(string token, int classId, string title)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Modules", new { classId, title });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
            title = $"GateC {Guid.NewGuid():N}"[..14],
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
        var email = $"gc{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Gate",
    lastName = "C Student",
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
