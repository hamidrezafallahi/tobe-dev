using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class FeatureFlagOnApiFactory : InstituteApiFactory
{
    protected override IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?>
        {
            ["Billing:ActivateOnPay"] = "true",
            ["Billing:OnlineGatewayEnabled"] = "true",
            ["Smtp:Enabled"] = "false",
            ["RateLimiting:Enabled"] = "false",
            ["Certificates:MinAttendancePercent"] = "90",
            ["Certificates:MinFinalPercent"] = "75"
        };
}

/// <summary>P095 — institute policy flags live in config and are read-only via GET /api/Features.</summary>
public class FeatureFlagTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public FeatureFlagTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P095_Developer_reads_flags_from_config()
    {
        var developer = await LoginAsync("developer@institute.local", "ChangeMe!123");
        var json = await GetJsonAsync(developer, "/api/Features");
        var data = json.GetProperty("data");
        Assert.Equal("config", data.GetProperty("source").GetString());
        Assert.False(data.GetProperty("activateOnPay").GetBoolean());
        Assert.False(data.GetProperty("onlineGatewayEnabled").GetBoolean());
        Assert.True(data.GetProperty("emailNotifications").GetBoolean());
        Assert.True(data.GetProperty("rateLimitingEnabled").GetBoolean());
        Assert.Equal(80, data.GetProperty("certificateMinAttendancePercent").GetInt32());
        Assert.Equal(70, data.GetProperty("certificateMinFinalPercent").GetInt32());
        Assert.Contains(
            data.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("configKey").GetString() == "Billing:ActivateOnPay"
                    && item.GetProperty("value").GetString() == "false");
    }

    [Theory]
    [InlineData("student@institute.local")]
    [InlineData("teacher@institute.local")]
    [InlineData("staff@institute.local")]
    [InlineData("director@institute.local")]
    public async Task P095_Student_teacher_staff_director_cannot_read_features(string email)
    {
        var token = await LoginAsync(email, "ChangeMe!123");
        using var req = AuthedGet(token, "/api/Features");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public void P095_Appsettings_and_env_example_declare_institute_policy_keys()
    {
        var appsettingsPath = FindRepoFile("BackEnd/Api/appsettings.json");
        using var appsettings = JsonDocument.Parse(File.ReadAllText(appsettingsPath));
        var root = appsettings.RootElement;
        Assert.False(root.GetProperty("Billing").GetProperty("ActivateOnPay").GetBoolean());
        Assert.False(root.GetProperty("Billing").GetProperty("OnlineGatewayEnabled").GetBoolean());
        Assert.False(root.GetProperty("Smtp").GetProperty("Enabled").GetBoolean());
        Assert.True(root.GetProperty("RateLimiting").GetProperty("Enabled").GetBoolean());
        Assert.Equal(80, root.GetProperty("Certificates").GetProperty("MinAttendancePercent").GetInt32());
        Assert.Equal(70, root.GetProperty("Certificates").GetProperty("MinFinalPercent").GetInt32());

        var env = File.ReadAllText(FindRepoFile(".env.example"));
        Assert.Contains("Billing__ActivateOnPay", env);
        Assert.Contains("Billing__OnlineGatewayEnabled", env);
        Assert.Contains("Smtp__Enabled", env);
        Assert.Contains("RateLimiting__Enabled", env);
        Assert.Contains("Certificates__MinAttendancePercent", env);
        Assert.Contains("Certificates__MinFinalPercent", env);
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
        using var req = AuthedGet(token, url);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private static HttpRequestMessage AuthedGet(string token, string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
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

public class FeatureFlagOnTests : IClassFixture<FeatureFlagOnApiFactory>
{
    private readonly HttpClient _client;

    public FeatureFlagOnTests(FeatureFlagOnApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P095_ExtraConfig_is_reflected_on_features_endpoint()
    {
        var developer = await LoginAsync("developer@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Features");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", developer);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("config", data.GetProperty("source").GetString());
        Assert.True(data.GetProperty("activateOnPay").GetBoolean());
        Assert.True(data.GetProperty("onlineGatewayEnabled").GetBoolean());
        Assert.False(data.GetProperty("emailNotifications").GetBoolean());
        Assert.False(data.GetProperty("rateLimitingEnabled").GetBoolean());
        Assert.Equal(90, data.GetProperty("certificateMinAttendancePercent").GetInt32());
        Assert.Equal(75, data.GetProperty("certificateMinFinalPercent").GetInt32());

        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var billingPolicy = await GetJsonAsync(director, "/api/Invoices/billing-policy");
        Assert.True(billingPolicy.GetProperty("data").GetProperty("activateOnPay").GetBoolean());
        Assert.True(billingPolicy.GetProperty("data").GetProperty("onlineGatewayEnabled").GetBoolean());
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
