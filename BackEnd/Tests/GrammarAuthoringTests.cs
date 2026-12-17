using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class GrammarAuthoringTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GrammarAuthoringTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P047_Teacher_creates_draft_staff_publishes()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var slug = $"p047-{Guid.NewGuid():N}"[..16];

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Grammar", new
        {
            title = "Present Perfect",
            slug,
            summary = "have/has + pp",
            level = "B1",
            contentHtml = (string?)null,
            contentMd = "## Form\n\n**have** + past participle",
            pdfPath = (string?)null,
            isPublished = true
        });
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
        var created = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.False(created.GetProperty("isPublished").GetBoolean());
        var id = created.GetProperty("id").GetInt32();

        var publicList = await GetJsonAsync(teacher, "/api/Grammar");
        Assert.DoesNotContain(
            publicList.GetProperty("data").EnumerateArray(),
            l => l.GetProperty("slug").GetString() == slug);

        using var slugReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Grammar/{slug}");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(slugReq)).StatusCode);

        using var teacherPublish = AuthedJson(teacher, HttpMethod.Post, $"/api/Grammar/{id}/publish", new { });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherPublish)).StatusCode);

        using var staffPublish = AuthedJson(director, HttpMethod.Post, $"/api/Grammar/{id}/publish", new { });
        (await _client.SendAsync(staffPublish)).EnsureSuccessStatusCode();

        var published = await GetJsonAsync(director, $"/api/Grammar/{slug}");
        Assert.Equal("Present Perfect", published.GetProperty("data").GetProperty("title").GetString());
        Assert.True(published.GetProperty("data").GetProperty("isPublished").GetBoolean());
        Assert.Contains("have", published.GetProperty("data").GetProperty("contentMd").GetString());
    }

    [Fact]
    public async Task P047_Teacher_cannot_edit_another_teachers_draft()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var slug = $"p047b-{Guid.NewGuid():N}"[..16];

        using var create = AuthedJson(teacher, HttpMethod.Post, "/api/Grammar", Lesson(slug));
        var id = JsonDocument.Parse(await (await _client.SendAsync(create)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var otherEmail = $"gth{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var createUser = AuthedJson(director, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email = otherEmail,
    firstName = "Other",
    lastName = "Grammar Teacher",
    password = "Teacher#12345",
    role = "Teacher",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        (await _client.SendAsync(createUser)).EnsureSuccessStatusCode();
        var other = await LoginAsync(otherEmail, "Teacher#12345");

        using var update = AuthedJson(other, HttpMethod.Put, $"/api/Grammar/{id}", Lesson(slug, "Hijack"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(update)).StatusCode);
    }

    [Fact]
    public async Task P047_Student_cannot_author_or_publish()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var create = AuthedJson(student, HttpMethod.Post, "/api/Grammar", Lesson("stu-draft"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(create)).StatusCode);

        using var publish = AuthedJson(student, HttpMethod.Post, "/api/Grammar/1/publish", new { });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(publish)).StatusCode);
    }

    [Fact]
    public async Task PC06B_Omitted_legacy_link_preserves_unreviewed_course_in_compatibility_mode()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var tag = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(director, HttpMethod.Post, "/api/Programs",
            new { name = "Grammar legacy " + tag, code = tag });
        var programResponse = await _client.SendAsync(createProgram);
        programResponse.EnsureSuccessStatusCode();
        var programId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var createCourse = AuthedJson(director, HttpMethod.Post, "/api/Courses",
            new { programId, name = "Legacy " + tag, levelCode = "B1" });
        var courseResponse = await _client.SendAsync(createCourse);
        courseResponse.EnsureSuccessStatusCode();
        var courseId = JsonDocument.Parse(await courseResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var slug = "pc06b-" + tag;
        using var create = AuthedJson(director, HttpMethod.Post, "/api/Grammar",
            new { title = "Legacy lesson", slug, summary = "Summary", level = "B1", relatedCourseId = courseId });
        var created = await _client.SendAsync(create);
        created.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var update = AuthedJson(director, HttpMethod.Put, $"/api/Grammar/{id}", Lesson(slug, "Edited lesson"));
        var result = await _client.SendAsync(update);
        result.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await result.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(courseId, data.GetProperty("relatedCourseId").GetInt32());
    }

    private static object Lesson(string slug, string title = "Draft Lesson") => new
    {
        title,
        slug,
        summary = "Summary",
        level = "B1",
        contentHtml = (string?)null,
        contentMd = "# Draft",
        pdfPath = (string?)null,
        isPublished = false
    };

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
