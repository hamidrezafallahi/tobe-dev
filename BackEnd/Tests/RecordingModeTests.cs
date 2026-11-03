using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class RecordingOffFactory : InstituteApiFactory
{
    protected override IReadOnlyDictionary<string, string?> ExtraConfig => new Dictionary<string, string?>
    {
        ["Recordings:Mode"] = "off",
    };
}

/// <summary>Recordings__Mode=off (the production default): the server refuses to start a class recording.</summary>
public class RecordingModeTests : IClassFixture<RecordingOffFactory>
{
    private readonly HttpClient _client;

    public RecordingModeTests(RecordingOffFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Recording_cannot_start_while_recording_is_turned_off()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var users = await GetJsonAsync(director, "/api/Users?role=Teacher");
        var teacherId = users.GetProperty("data")[0].GetProperty("id").GetInt32();
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recordings")
        {
            Content = JsonContent.Create(new { mimeType = "video/webm" })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        var res = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("turned off", await res.Content.ReadAsStringAsync());
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Classes")
        {
            Content = JsonContent.Create(new { title = $"Rec {Guid.NewGuid():N}"[..14], level = "B1", termId, teacherUserId, capacity = 10 })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
