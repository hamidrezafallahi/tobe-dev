using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Staff cannot create or manage Director/Developer accounts; Director cannot touch Developer.</summary>
public class UserRoleAssignmentTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public UserRoleAssignmentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("staff@institute.local", "Director", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Developer", HttpStatusCode.Forbidden)]
    [InlineData("staff@institute.local", "Staff", HttpStatusCode.OK)]
    [InlineData("staff@institute.local", "Teacher", HttpStatusCode.OK)]
    [InlineData("director@institute.local", "Developer", HttpStatusCode.Forbidden)]
    [InlineData("director@institute.local", "Director", HttpStatusCode.OK)]
    [InlineData("developer@institute.local", "Developer", HttpStatusCode.OK)]
    public async Task Create_user_respects_caller_role(string callerEmail, string role, HttpStatusCode expected)
    {
        var caller = await LoginAsync(callerEmail, "ChangeMe!123");
        using var req = AuthedJson(caller, HttpMethod.Post, "/api/Users", new
        {
            email = $"ra{Guid.NewGuid():N}"[..12] + "@institute.local",
            fullName = "Role Assignment",
            password = "Account#12345",
            role
        });
        Assert.Equal(expected, (await _client.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task Staff_cannot_promote_a_student_to_director()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var studentId = await CreateUserAsync(director, "Student");

        using var req = AuthedJson(staff, HttpMethod.Put, $"/api/Users/{studentId}", new
        {
            fullName = "Promoted",
            phone = (string?)null,
            role = "Director",
            isActive = true,
            newPassword = (string?)null
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);

        var user = await GetJsonAsync(director, $"/api/Users/{studentId}");
        Assert.Equal("Student", user.GetProperty("data").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Staff_cannot_reset_password_or_delete_a_director()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var targetId = await CreateUserAsync(director, "Director");

        using var reset = AuthedJson(staff, HttpMethod.Put, $"/api/Users/{targetId}", new
        {
            fullName = "Target Director",
            phone = (string?)null,
            role = "Director",
            isActive = true,
            newPassword = "Takeover#12345"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(reset)).StatusCode);

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/Users/{targetId}");
        delete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staff);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(delete)).StatusCode);

        var user = await GetJsonAsync(director, $"/api/Users/{targetId}");
        Assert.True(user.GetProperty("data").GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Staff_can_still_edit_a_student()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var studentId = await CreateUserAsync(director, "Student");

        using var req = AuthedJson(staff, HttpMethod.Put, $"/api/Users/{studentId}", new
        {
            fullName = "Renamed Student",
            phone = (string?)null,
            role = "Student",
            isActive = true,
            newPassword = "Student#54321"
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateUserAsync(string token, string role)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            email = $"ra{Guid.NewGuid():N}"[..12] + "@institute.local",
            fullName = $"Target {role}",
            password = "Account#12345",
            role
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
