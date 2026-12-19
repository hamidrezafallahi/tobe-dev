using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class CatalogTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CatalogTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Student_cannot_manage_catalog()
    {
        var token = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Courses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Course_metadata_and_class_configuration_are_independent()
    {
        var token = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = Guid.NewGuid().ToString("N");
        using var request = AuthedJson(token, HttpMethod.Post, "/api/Courses", new { name = code, code, description = "Catalog description" });
        var response = await _client.SendAsync(request); response.EnsureSuccessStatusCode();
        var course = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var courseId = course.GetProperty("id").GetInt32();
        Assert.Equal(code.ToUpperInvariant(), course.GetProperty("code").GetString());
        Assert.False(course.TryGetProperty("levelCode", out _));
        var termId = await FirstOpenTermIdAsync(token);
        foreach(var plan in new[] { ("A1", 12, 60), ("B1", 20, 90) })
        {
            using var create = AuthedJson(token, HttpMethod.Post, "/api/Classes", new { courseId, termId, title = code + plan.Item1, level = plan.Item1, capacity = 8, plannedSessionCount = plan.Item2, sessionDurationMinutes = plan.Item3 });
            var created = await _client.SendAsync(create); created.EnsureSuccessStatusCode();
            var data = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal(courseId, data.GetProperty("courseId").GetInt32());
            Assert.Equal(plan.Item1, data.GetProperty("level").GetString());
            Assert.Equal(plan.Item2, data.GetProperty("plannedSessionCount").GetInt32());
        }
        using var duplicate = AuthedJson(token, HttpMethod.Post, "/api/Courses", new { name = "Duplicate " + code, code });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(duplicate)).StatusCode);
        using var delete = AuthedJson(token, HttpMethod.Delete, $"/api/Courses/{courseId}", new {});
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(delete)).StatusCode);
        using var missing = AuthedJson(token, HttpMethod.Post, "/api/Classes", new {courseId,termId,title="Missing settings",level="A1",capacity=8});
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.SendAsync(missing)).StatusCode);
        using var overflow = AuthedJson(token,HttpMethod.Post,"/api/Classes",new {courseId,termId,title="Overflow",level="A1",capacity=11,plannedSessionCount=12,sessionDurationMinutes=60});
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.SendAsync(overflow)).StatusCode);
    }

    [Fact]
    public async Task Class_plan_edit_preserves_omitted_fields()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"PE{Guid.NewGuid():N}"[..10];
        using var programRequest = AuthedJson(director, HttpMethod.Post, "/api/Courses", new { name = $"Plan {code}", code });
        var programResponse = await _client.SendAsync(programRequest);
        programResponse.EnsureSuccessStatusCode();
        var catalogCourseId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var termId = await FirstOpenTermIdAsync(director);
        using var create = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = code, level = "A1", termId, courseId = catalogCourseId, capacity = 8,
            plannedSessionCount = 24, sessionDurationMinutes = 90, syllabusSummary = "Unit 1"
        });
        var created = await _client.SendAsync(create);
        created.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var update = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "A2", termId, capacity = 8, isActive = true,
            courseId = catalogCourseId, plannedSessionCount = 30, sessionDurationMinutes = 60, syllabusSummary = "Unit 2"
        });
        (await _client.SendAsync(update)).EnsureSuccessStatusCode();
        using var oldClient = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B1", termId, capacity = 8, isActive = true
        });
        (await _client.SendAsync(oldClient)).EnsureSuccessStatusCode();
        using var invalid = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B2", termId, capacity = 8, isActive = true,
            plannedSessionCount = 0
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalid)).StatusCode);
        var detail = (await GetJsonAsync(director, $"/api/Classes/{id}")).GetProperty("data");
        Assert.Equal("B1", detail.GetProperty("level").GetString());
        Assert.Equal(catalogCourseId, detail.GetProperty("courseId").GetInt32());
        Assert.Equal(30, detail.GetProperty("plannedSessionCount").GetInt32());
        Assert.Equal(60, detail.GetProperty("sessionDurationMinutes").GetInt32());
        Assert.Equal("Unit 2", detail.GetProperty("syllabusSummary").GetString());
        Assert.Equal($"Plan {code}", detail.GetProperty("courseName").GetString());
        using var tooLong = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B2", termId, capacity = 8, isActive = true,
            syllabusSummary = new string('x', 2001)
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(tooLong)).StatusCode);
        using var clear = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{id}", new
        {
            title = code, level = "B1", termId, capacity = 8, isActive = true,
            syllabusSummary = ""
        });
        (await _client.SendAsync(clear)).EnsureSuccessStatusCode();
        var cleared = (await GetJsonAsync(director, $"/api/Classes/{id}")).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("syllabusSummary").ValueKind);
    }

    private async Task<int> FirstOpenTermIdAsync(string token)
    {
        var json = await GetJsonAsync(token, "/api/Terms");
        foreach (var term in json.GetProperty("data").EnumerateArray())
        {
            if (term.GetProperty("status").GetString() != "Closed")
                return term.GetProperty("id").GetInt32();
        }

        throw new InvalidOperationException("No open term in seed.");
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
