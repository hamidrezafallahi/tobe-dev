using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class TeacherScheduleConflictApiTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public TeacherScheduleConflictApiTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P026_Overlapping_schedule_for_same_teacher_is_conflict()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classA = await CreateClassAsync(director, teacherId, "A");
        var classB = await CreateClassAsync(director, teacherId, "B");
        var day = (int)DayOfWeek.Wednesday;

        using var first = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classA,
            dayOfWeek = day,
            startTime = "10:00:00",
            endTime = "11:30:00"
        });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();

        using var second = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classB,
            dayOfWeek = day,
            startTime = "11:00:00",
            endTime = "12:00:00"
        });
        var res = await _client.SendAsync(second);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Contains("overlapping", json.GetProperty("error").GetString() ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task P026_Adjacent_and_other_teacher_can_save()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classA = await CreateClassAsync(director, teacherId, "Adj");
        var day = (int)DayOfWeek.Thursday;

        using var first = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classA,
            dayOfWeek = day,
            startTime = "09:00:00",
            endTime = "10:00:00"
        });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();

        using var adjacent = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classA,
            dayOfWeek = day,
            startTime = "10:00:00",
            endTime = "11:00:00"
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(adjacent)).StatusCode);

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
        var teacherRes = await _client.SendAsync(createTeacher);
        teacherRes.EnsureSuccessStatusCode();
        var otherTeacherId = JsonDocument.Parse(await teacherRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var classOther = await CreateClassAsync(director, otherTeacherId, "Oth");

        using var otherSlot = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classOther,
            dayOfWeek = day,
            startTime = "09:00:00",
            endTime = "10:00:00"
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(otherSlot)).StatusCode);
    }

    [Fact]
    public async Task P026_Update_that_overlaps_another_class_is_conflict()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classA = await CreateClassAsync(director, teacherId, "U1");
        var classB = await CreateClassAsync(director, teacherId, "U2");
        var day = (int)DayOfWeek.Friday;

        using var a = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classA,
            dayOfWeek = day,
            startTime = "14:00:00",
            endTime = "15:00:00"
        });
        (await _client.SendAsync(a)).EnsureSuccessStatusCode();

        using var b = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = classB,
            dayOfWeek = day,
            startTime = "16:00:00",
            endTime = "17:00:00"
        });
        var bRes = await _client.SendAsync(b);
        bRes.EnsureSuccessStatusCode();
        var scheduleBId = JsonDocument.Parse(await bRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var update = AuthedJson(director, HttpMethod.Put, $"/api/Schedules/{scheduleBId}", new
        {
            dayOfWeek = day,
            startTime = "14:30:00",
            endTime = "15:30:00"
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(update)).StatusCode);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, string prefix)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"{prefix} {Guid.NewGuid():N}"[..14],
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
