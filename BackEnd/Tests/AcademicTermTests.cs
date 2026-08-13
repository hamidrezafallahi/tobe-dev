using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class AcademicTermTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public AcademicTermTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P013_Student_cannot_manage_terms()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Terms");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P013_Staff_can_create_close_and_reopen_term()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var code = $"T{Guid.NewGuid():N}"[..12];
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/Terms")
        {
            Content = JsonContent.Create(new
            {
                name = "Summer term",
                code,
                startDate = "2026-06-01",
                endDate = "2026-09-01"
            })
        };
        create.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Open", json.GetProperty("data").GetProperty("status").GetString());
        var id = json.GetProperty("data").GetProperty("id").GetInt32();

        using var close = new HttpRequestMessage(HttpMethod.Post, $"/api/Terms/{id}/close");
        close.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var closed = await _client.SendAsync(close);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var closedJson = JsonDocument.Parse(await closed.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Closed", closedJson.GetProperty("data").GetProperty("status").GetString());

        using var open = new HttpRequestMessage(HttpMethod.Post, $"/api/Terms/{id}/open");
        open.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var opened = await _client.SendAsync(open);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var openedJson = JsonDocument.Parse(await opened.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Open", openedJson.GetProperty("data").GetProperty("status").GetString());
    }

    [Fact]
    public async Task P013_Invalid_dates_and_duplicate_code_are_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var badDates = new HttpRequestMessage(HttpMethod.Post, "/api/Terms")
        {
            Content = JsonContent.Create(new
            {
                name = "Bad",
                code = $"B{Guid.NewGuid():N}"[..10],
                startDate = "2026-09-01",
                endDate = "2026-06-01"
            })
        };
        badDates.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var bad = await _client.SendAsync(badDates);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var code = $"D{Guid.NewGuid():N}"[..10];
        using var first = AuthedJson(director, HttpMethod.Post, "/api/Terms", new
        {
            name = "One",
            code,
            startDate = "2026-01-01",
            endDate = "2026-06-01"
        });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(first)).StatusCode);

        using var dup = AuthedJson(director, HttpMethod.Post, "/api/Terms", new
        {
            name = "Two",
            code,
            startDate = "2026-07-01",
            endDate = "2026-12-01"
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(dup)).StatusCode);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
