using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class CefrLevelTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public CefrLevelTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P016_Levels_endpoint_returns_domain_codes()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var json = await GetJsonAsync(director, "/api/Levels");
        var codes = json.GetProperty("data").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Contains("Pre-A1", codes);
        Assert.Contains("A1+", codes);
        Assert.Contains("B1", codes);
        Assert.Contains("C2", codes);
        Assert.Equal(11, codes.Count);
    }

    [Fact]
    public async Task P016_Freeform_class_level_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var termId = await FirstOpenTermIdAsync(director);
        using var req = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = "Freeform level class",
            level = "Beginner",
            termId,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task P016_Freeform_course_level_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var programs = await GetJsonAsync(director, "/api/Programs");
        var programId = programs.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(director, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = $"Freeform {Guid.NewGuid():N}"[..12],
            levelCode = "Intermediate",
            defaultCapacity = 10,
            defaultDurationMinutes = 90
        });
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task P016_Class_level_is_normalized_to_canonical_cefr()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var termId = await FirstOpenTermIdAsync(director);
        using var req = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = "Normalized CEFR class",
            level = "b1+",
            termId,
            capacity = 8
        });
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("B1+", json.GetProperty("data").GetProperty("level").GetString());
    }

    [Fact]
    public async Task P016_PreA1_aliases_normalize()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var termId = await FirstOpenTermIdAsync(director);
        using var req = AuthedJson(director, HttpMethod.Post, "/api/Classes", new
        {
            title = "Pre A1 class",
            level = "pre a1",
            termId,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Pre-A1", json.GetProperty("data").GetProperty("level").GetString());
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
