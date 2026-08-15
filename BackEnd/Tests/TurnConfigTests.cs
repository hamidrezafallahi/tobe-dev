using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P069 — TURN prod config surface (ICE API must expose usable turn: credentials).</summary>
public class TurnConfigTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public TurnConfigTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P069_Ice_servers_turn_entry_has_urls_username_and_credential()
    {
        var token = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/ice-servers");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();

        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean());
        var servers = json.GetProperty("data").GetProperty("iceServers").EnumerateArray().ToList();

        var turn = Assert.Single(servers, s =>
            (s.GetProperty("urls").GetString() ?? "")
                .StartsWith("turn:", StringComparison.OrdinalIgnoreCase));

        var urls = turn.GetProperty("urls").GetString()!;
        Assert.Contains(":3478", urls);
        Assert.False(string.IsNullOrWhiteSpace(turn.GetProperty("username").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(turn.GetProperty("credential").GetString()));
    }

    [Fact]
    public void P069_Prod_coturn_compose_file_exists_with_required_env()
    {
        var path = FindRepoFile(Path.Combine("deploy", "coturn", "docker-compose.yml"));
        Assert.True(File.Exists(path), $"Missing prod TURN compose at {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("TURN_EXTERNAL_IP", text);
        Assert.Contains("TURN_USERNAME", text);
        Assert.Contains("TURN_CREDENTIAL", text);
        Assert.Contains("49160-49200", text);
        Assert.Contains("coturn/coturn:4.6", text);
    }

    [Fact]
    public void P069_Turn_ops_doc_covers_two_network_nat_checklist()
    {
        var path = FindRepoFile("TURN.md");
        Assert.True(File.Exists(path), $"Missing TURN.md at {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("NAT دو شبکه", text);
        Assert.Contains("deploy/coturn", text);
        Assert.Contains("webrtc-internals", text);
        Assert.Contains("relay", text);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
                return candidate;
            if (File.Exists(Path.Combine(dir.FullName, "ROADMAP.md")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
    }
}
