using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Common.SessionQuality;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P078 — Session quality telemetry (packet-loss proxy) + Dev dashboard API.</summary>
public class SessionQualityTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public SessionQualityTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ISessionQualityStore>().Clear();
    }

    [Fact]
    public async Task P078_Report_appears_on_quality_samples_for_developer()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var sessionId = await OpenSessionAsync(teacher, classId);

        await using var teacherHub = BuildHub(teacher);
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync(
            "ReportSessionQuality",
            "peer-conn-1",
            42,
            3.5,
            7L,
            193L,
            48.2);

        var developer = await LoginAsync("developer@institute.local", "ChangeMe!123");

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/quality-samples?take=20");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", developer);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean());
        var samples = json.GetProperty("data").GetProperty("samples").EnumerateArray().ToList();
        Assert.NotEmpty(samples);
        var hit = Assert.Single(samples, s =>
            s.GetProperty("sessionId").GetInt32() == sessionId
            && s.GetProperty("peerConnectionId").GetString() == "peer-conn-1");
        Assert.Equal(3.5, hit.GetProperty("packetLossPercent").GetDouble());
        Assert.Equal(7, hit.GetProperty("packetsLost").GetInt64());
        Assert.Equal(193, hit.GetProperty("packetsReceived").GetInt64());

        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P078_Student_cannot_read_quality_samples()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var studentId = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/LiveSessions/quality-samples");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var res = await _client.SendAsync(req);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public void P078_Store_trims_and_filters_by_session()
    {
        var store = new SessionQualityStore();
        for (var i = 0; i < 3; i++)
        {
            store.Add(new LanguageInstitute.Application.Dtos.SessionQualitySampleDto(
                DateTime.UtcNow, 1, 10, $"c-{i}", 20, i, i, 100, 10));
        }
        store.Add(new LanguageInstitute.Application.Dtos.SessionQualitySampleDto(
            DateTime.UtcNow, 2, 10, "other", 20, 9, 1, 10, null));

        var forOne = store.Recent(10, sessionId: 1);
        Assert.Equal(3, forOne.Count);
        Assert.All(forOne, s => Assert.Equal(1, s.SessionId));
    }

    private HubConnection BuildHub(string token)
    {
        var hubUrl = new Uri(_client.BaseAddress!, "/hubs/classroom");
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    private Task<int> OpenSessionAsync(string teacherToken, int classId)
        => TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacherToken, classId);

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"sq{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Quality",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> StudentEmailAsync(string directorToken, int userId)
    {
        var json = await GetJsonAsync(directorToken, $"/api/Users/{userId}");
        return json.GetProperty("data").GetProperty("email").GetString()!;
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Qual {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> FindUserIdAsync(string token, string role)
    {
        var json = await GetJsonAsync(token, $"/api/Users?role={role}");
        return json.GetProperty("data")[0].GetProperty("id").GetInt32();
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
