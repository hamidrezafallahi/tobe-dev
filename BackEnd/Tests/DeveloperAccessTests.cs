using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Developer is ops superuser for educational APIs; Features / quality-samples stay Developer-only tools.
/// </summary>
public class DeveloperAccessTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public DeveloperAccessTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Developer_can_use_educational_apis_and_keeps_dev_tools()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var developer = await LoginAsync("developer@institute.local", "ChangeMe!123");
        var terms = await GetJsonAsync(director, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, $"/api/DirectorDashboard?termId={termId}"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, "/api/AuditLogs"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, $"/api/Invoices/revenue?termId={termId}"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, "/api/Classes"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, "/api/LiveSessions/active"));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, "/api/Features"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(developer, "/api/LiveSessions/quality-samples?take=5"));

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(director, "/api/Features"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(director, "/api/LiveSessions/quality-samples?take=5"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(director, "/api/AuditLogs"));
    }

    private async Task<HttpStatusCode> StatusAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        return res.StatusCode;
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
}
