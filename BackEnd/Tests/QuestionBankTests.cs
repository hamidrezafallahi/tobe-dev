using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class QuestionBankTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public QuestionBankTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P041_Teacher_creates_leveled_bank_item_and_lists_by_level()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var prompt = $"Articles {Guid.NewGuid():N}"[..20];

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq(prompt, "B1"));
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal("B1", created.GetProperty("levelCode").GetString());
        Assert.True(created.GetProperty("choices")[0].GetProperty("isCorrect").GetBoolean());

        var list = await GetJsonAsync(teacher, "/api/QuestionBank?level=B1");
        Assert.Contains(
            list.GetProperty("data").EnumerateArray(),
            i => i.GetProperty("prompt").GetString() == prompt);
    }

    [Fact]
    public async Task P041_Same_bank_item_can_be_reused_in_two_class_quizzes()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classA = await CreateClassAsync(director, teacherId);
        var classB = await CreateClassAsync(director, teacherId);

        var prompt = $"Reuse {Guid.NewGuid():N}"[..18];
        using var bankReq = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq(prompt, "B1"));
        var bankRes = await _client.SendAsync(bankReq);
        bankRes.EnsureSuccessStatusCode();
        var bankId = JsonDocument.Parse(await bankRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var quizA = await CreateQuizFromBankAsync(teacher, classA, bankId);
        var quizB = await CreateQuizFromBankAsync(teacher, classB, bankId);

        Assert.Equal(prompt, quizA.GetProperty("questions")[0].GetProperty("prompt").GetString());
        Assert.Equal(prompt, quizB.GetProperty("questions")[0].GetProperty("prompt").GetString());
        Assert.Equal(bankId, quizA.GetProperty("questions")[0].GetProperty("bankItemId").GetInt32());
        Assert.Equal(bankId, quizB.GetProperty("questions")[0].GetProperty("bankItemId").GetInt32());
        Assert.NotEqual(
            quizA.GetProperty("questions")[0].GetProperty("id").GetInt32(),
            quizB.GetProperty("questions")[0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task P041_Duplicate_bank_item_on_same_quiz_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var bankReq = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq("Dup", "B1"));
        var bankRes = await _client.SendAsync(bankReq);
        bankRes.EnsureSuccessStatusCode();
        var bankId = JsonDocument.Parse(await bankRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var quiz = await CreateQuizFromBankAsync(teacher, classId, bankId);
        var quizId = quiz.GetProperty("id").GetInt32();

        using var attach = AuthedJson(
            teacher,
            HttpMethod.Post,
            $"/api/Quizzes/{quizId}/questions/from-bank",
            new { bankItemIds = new[] { bankId } });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(attach)).StatusCode);
    }

    [Fact]
    public async Task P041_Student_cannot_access_question_bank()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var list = new HttpRequestMessage(HttpMethod.Get, "/api/QuestionBank");
        list.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(list)).StatusCode);

        using var create = AuthedJson(student, HttpMethod.Post, "/api/QuestionBank", BankMcq("Nope", "A1"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(create)).StatusCode);
    }

    [Fact]
    public async Task P041_Invalid_cefr_level_is_rejected()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq("Bad level", "Z9"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(create)).StatusCode);
    }

    [Fact]
    public async Task P041_Level_filter_excludes_other_levels()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var a1 = $"A1 {Guid.NewGuid():N}"[..16];
        var c1 = $"C1 {Guid.NewGuid():N}"[..16];
        using var createA1 = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq(a1, "A1"));
        (await _client.SendAsync(createA1)).EnsureSuccessStatusCode();
        using var createC1 = AuthedJson(teacher, HttpMethod.Post, "/api/QuestionBank", BankMcq(c1, "C1"));
        (await _client.SendAsync(createC1)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(teacher, "/api/QuestionBank?level=A1");
        var prompts = list.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("prompt").GetString())
            .ToList();
        Assert.Contains(a1, prompts);
        Assert.DoesNotContain(c1, prompts);
    }

    private async Task<JsonElement> CreateQuizFromBankAsync(string token, int classId, int bankItemId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Quizzes", new
        {
            classId,
            title = $"From bank {Guid.NewGuid():N}"[..18],
            maxScore = 10,
            isPublished = true,
            questions = Array.Empty<object>(),
            bankItemIds = new[] { bankItemId }
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
    }

    private static object BankMcq(string prompt, string levelCode) => new
    {
        prompt,
        type = 0,
        levelCode,
        choices = new object[]
        {
            new { text = "a", isCorrect = true, sortOrder = 0 },
            new { text = "an", isCorrect = false, sortOrder = 1 },
            new { text = "the", isCorrect = false, sortOrder = 2 }
        }
    };

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Bk {Guid.NewGuid():N}"[..14],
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
