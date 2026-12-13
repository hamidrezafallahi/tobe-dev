using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// P099 — feature freeze + Sev-1/Sev-2 inventory for the PRODUCT §8 pilot path.
/// Does not sign Gate F (P100).
/// </summary>
public class FreezeP099Tests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public FreezeP099Tests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public void P099_Freeze_document_lists_bugfix_only_and_not_gate_f()
    {
        var path = FindRepoFile("FREEZE_P099.md");
        Assert.True(File.Exists(path), "Missing FREEZE_P099.md");
        var text = File.ReadAllText(path);
        Assert.Contains("فقط bugfix", text, StringComparison.Ordinal);
        Assert.Contains("فریز", text, StringComparison.Ordinal);
        Assert.Contains("Sev-1", text, StringComparison.Ordinal);
        Assert.Contains("P099-S2-users", text, StringComparison.Ordinal);
        Assert.Contains("Gate F", text, StringComparison.Ordinal);
        Assert.Contains("PilotP098Tests", text, StringComparison.Ordinal);
        Assert.DoesNotContain("سایت آموزشگاهی کامل مجاز", text, StringComparison.Ordinal);
    }

    [Fact]
    public void P099_Staff_users_ui_sends_password_and_drops_sample_users()
    {
        var script = FindRepoFile("FrontEnd/scripts/freeze-p099-smoke.mjs");
        Assert.True(File.Exists(script), $"Missing {script}");

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "node",
            Arguments = $"\"{script}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(script)!
        };
        using var proc = System.Diagnostics.Process.Start(psi)!;
        // Read stderr concurrently: a large stderr write would otherwise block the child and hang the test.
        var stderrTask = proc.StandardError.ReadToEndAsync();
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = stderrTask.GetAwaiter().GetResult();
        proc.WaitForExit(60_000);
        Assert.True(proc.ExitCode == 0, $"smoke failed: {stderr}\n{stdout}");
        Assert.Contains("P099_FREEZE_UI_OK", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task P099_Create_user_without_password_is_rejected_then_staff_can_create_with_password()
    {
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var email = $"p99{Guid.NewGuid():N}"[..12] + "@institute.local";

        using var missing = AuthedJson(staff, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "P099 No Password",
            role = "Student"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(missing)).StatusCode);

        using var ok = AuthedJson(staff, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "P099 With Password",
            password = "Student#12345",
            role = "Student"
        });
        var res = await _client.SendAsync(ok);
        res.EnsureSuccessStatusCode();
        var token = await LoginAsync(email, "Student#12345");
        Assert.False(string.IsNullOrWhiteSpace(token));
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
