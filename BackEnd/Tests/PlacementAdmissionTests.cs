using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class PlacementAdmissionTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public PlacementAdmissionTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P028_Student_cannot_view_class_suggestions()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Placement/suggestions?studentUserId=1");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task P028_Staff_sees_same_level_classes_and_can_enroll()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var code = $"PA{Guid.NewGuid():N}"[..12];
        using var program = AuthedJson(director, HttpMethod.Post, "/api/Courses", new { name = code, code });
        var programResponse = await _client.SendAsync(program);
        programResponse.EnsureSuccessStatusCode();
        var catalogCourseId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var classId = await CreateClassAsync(director, teacherId, "C2", catalogCourseId);

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        await SubmitAllCorrectAsync(studentToken);

        var suggestions = await GetJsonAsync(director, $"/api/Placement/suggestions?studentUserId={student.Id}");
        var data = suggestions.GetProperty("data");
        Assert.Equal("C2", data.GetProperty("latestAttempt").GetProperty("recommendedLevel").GetString());
        var suggested = data.GetProperty("suggestedClasses").EnumerateArray()
            .First(c => c.GetProperty("classId").GetInt32() == classId);
        Assert.Equal("C2", suggested.GetProperty("level").GetString());
        Assert.Equal(catalogCourseId, suggested.GetProperty("courseId").GetInt32());
        Assert.Equal(code, suggested.GetProperty("courseName").GetString());
        Assert.False(suggested.GetProperty("alreadyEnrolled").GetBoolean());

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student.Id
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(enroll)).StatusCode);

        var after = await GetJsonAsync(director, $"/api/Placement/suggestions?studentUserId={student.Id}");
        var row = after.GetProperty("data").GetProperty("suggestedClasses").EnumerateArray()
            .First(c => c.GetProperty("classId").GetInt32() == classId);
        Assert.True(row.GetProperty("alreadyEnrolled").GetBoolean());
    }

    private async Task SubmitAllCorrectAsync(string studentToken)
    {
        var list = await GetJsonAsync(studentToken, "/api/Placement");
        var testId = list.GetProperty("data")[0].GetProperty("id").GetInt32();
        var detail = await GetJsonAsync(studentToken, $"/api/Placement/{testId}");
        var answers = detail.GetProperty("data").GetProperty("questions").EnumerateArray().Select(q =>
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
            return new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choices.First(c => c.GetProperty("text").GetString() == correctText)
                    .GetProperty("id").GetInt32()
            };
        }).ToList();

        using var submit = AuthedJson(studentToken, HttpMethod.Post, $"/api/Placement/{testId}/attempts", new { answers });
        (await _client.SendAsync(submit)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, string level, int? catalogCourseId = null)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Plc {Guid.NewGuid():N}"[..14],
            level,
            termId,
            teacherUserId,
            courseId = catalogCourseId ?? (await GetJsonAsync(token, "/api/Courses")).GetProperty("data")[0].GetProperty("id").GetInt32(),
            plannedSessionCount = 24,
            sessionDurationMinutes = 90,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Admit",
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
