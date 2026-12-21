using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class PlacementAttemptTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public PlacementAttemptTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P027_Student_submits_mcq_and_recommended_level_is_stored()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var list = await GetJsonAsync(student, "/api/Placement");
        Assert.True(list.GetProperty("data").GetArrayLength() >= 1);
        var testId = list.GetProperty("data")[0].GetProperty("id").GetInt32();

        var detail = await GetJsonAsync(student, $"/api/Placement/{testId}");
        var questions = detail.GetProperty("data").GetProperty("questions").EnumerateArray().ToList();
        Assert.True(questions.Count >= 4);

        var answers = questions.Select(q =>
        {
            var prompt = q.GetProperty("prompt").GetString() ?? "";
            var choices = q.GetProperty("choices").EnumerateArray().ToList();
            var correctText = prompt switch
            {
                var p when p.Contains("every day") => "goes",
                var p when p.Contains("2019") => "since",
                var p when p.Contains("nevertheless") => "however",
                _ => "Future perfect"
            };
            var choice = choices.First(c => c.GetProperty("text").GetString() == correctText);
            return new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choice.GetProperty("id").GetInt32()
            };
        }).ToList();

        using var submit = AuthedJson(student, HttpMethod.Post, $"/api/Placement/{testId}/attempts", new { answers });
        var res = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("C2", data.GetProperty("recommendedLevel").GetString());
        Assert.Equal(questions.Count, data.GetProperty("rawScore").GetInt32());
        Assert.NotNull(data.GetProperty("completedAt").GetString());

        var mine = await GetJsonAsync(student, "/api/Placement/attempts/mine");
        var stored = mine.GetProperty("data").EnumerateArray().First();
        Assert.Equal("C2", stored.GetProperty("recommendedLevel").GetString());
        Assert.Equal(testId, stored.GetProperty("testId").GetInt32());
    }

    [Fact]
    public async Task P027_Student_cannot_see_correct_flags_on_questions()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var list = await GetJsonAsync(student, "/api/Placement");
        var testId = list.GetProperty("data")[0].GetProperty("id").GetInt32();
        var detail = await GetJsonAsync(student, $"/api/Placement/{testId}");
        var json = detail.GetProperty("data").ToString();
        Assert.DoesNotContain("isCorrect", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Staff_can_preview_but_cannot_record_a_learner_attempt()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var list = await GetJsonAsync(director, "/api/Placement");
        var testId = list.GetProperty("data")[0].GetProperty("id").GetInt32();
        var detail = await GetJsonAsync(director, $"/api/Placement/{testId}");
        Assert.NotEmpty(detail.GetProperty("data").GetProperty("questions").EnumerateArray());

        using var request = AuthedJson(director, HttpMethod.Post, $"/api/Placement/{testId}/attempts", new { answers = Array.Empty<object>() });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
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
