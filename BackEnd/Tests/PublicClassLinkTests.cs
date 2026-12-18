using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>A teacher can share a public link to an open class; anyone signed in may enter with it.</summary>
public class PublicClassLinkTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public PublicClassLinkTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Outsider_joins_with_link_and_is_locked_out_after_it_is_turned_off()
    {
        var (director, teacher, sessionId) = await ArrangeSessionAsync();
        var (outsider, _) = await CreateStudentAsync(director);

        // Not a member: the room refuses them without the link.
        await using (var early = BuildHub(outsider))
        {
            await early.StartAsync();
            await Assert.ThrowsAsync<HubException>(() => early.InvokeAsync("JoinRoom", sessionId));
        }

        var token = await EnableLinkAsync(teacher, sessionId);
        Assert.Equal(22, token.Length);
        Assert.Equal(token, await EnableLinkAsync(teacher, sessionId));

        var pass = await SendAsync(outsider, HttpMethod.Post, $"/api/LiveSessions/public/{token}/join");
        Assert.Equal(HttpStatusCode.OK, pass.StatusCode);
        Assert.Equal(sessionId, (await JsonAsync(pass)).GetProperty("data").GetProperty("sessionId").GetInt32());

        var lobby = await SendAsync(outsider, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/lobby");
        Assert.Equal(HttpStatusCode.OK, lobby.StatusCode);
        // A pass is not presence: nobody is shown inside before they actually enter.
        Assert.Empty((await JsonAsync(lobby)).GetProperty("data").GetProperty("inside").EnumerateArray());

        await using var hub = BuildHub(outsider);
        var state = await JoinAsync(hub, sessionId);
        Assert.False(state.GetProperty("awaitingAdmission").GetBoolean());
        await hub.InvokeAsync("LeaveRoom");
        await hub.StopAsync();

        var off = await SendAsync(teacher, HttpMethod.Delete, $"/api/LiveSessions/{sessionId}/public-link");
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        var link = await JsonAsync(await SendAsync(teacher, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/public-link"));
        Assert.Equal(JsonValueKind.Null, link.GetProperty("data").GetProperty("token").ValueKind);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(outsider, HttpMethod.Post, $"/api/LiveSessions/public/{token}/join")).StatusCode);
        await using var again = BuildHub(outsider);
        await again.StartAsync();
        await Assert.ThrowsAsync<HubException>(() => again.InvokeAsync("JoinRoom", sessionId));
    }

    [Fact]
    public async Task Only_the_teacher_manages_the_link_and_staff_cannot_use_it()
    {
        var (director, teacher, sessionId) = await ArrangeSessionAsync();
        var (student, _) = await CreateStudentAsync(director);
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/public-link")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(student, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/public-link")).StatusCode);

        var token = await EnableLinkAsync(teacher, sessionId);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(staff, HttpMethod.Post, $"/api/LiveSessions/public/{token}/join")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(student, HttpMethod.Post, "/api/LiveSessions/public/not-a-real-token-xxxx/join")).StatusCode);

        // Closing the class retires its link.
        (await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/public/{token}/join")).StatusCode);
    }

    [Fact]
    public async Task Guest_enters_with_only_a_name_and_reaches_nothing_but_the_classroom()
    {
        var (director, teacher, sessionId) = await ArrangeSessionAsync();
        var token = await EnableLinkAsync(teacher, sessionId);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsJsonAsync($"/api/LiveSessions/public/{token}/guest", new
{
    firstName = "",
    lastName = "Fixture",
    phone = "+12025550123",
    isForeignNational = true,
    phoneCountryCode = "IR"
})).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PostAsJsonAsync("/api/LiveSessions/public/not-a-real-token-xxxx/guest", new
{
    firstName = "Sara",
    lastName = "Fixture",
    phone = "+12025550123",
    isForeignNational = true,
    phoneCountryCode = "IR"
})).StatusCode);

        var res = await _client.PostAsJsonAsync($"/api/LiveSessions/public/{token}/guest", new
{
    firstName = "Sara",
    lastName = "Fixture",
    phone = "+12025550123",
    isForeignNational = true,
    phoneCountryCode = "IR"
});
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = (await JsonAsync(res)).GetProperty("data");
        Assert.Equal(sessionId, data.GetProperty("sessionId").GetInt32());
        var guest = data.GetProperty("accessToken").GetString()!;

        var me = (await JsonAsync(await SendAsync(guest, HttpMethod.Get, "/api/Identity/me"))).GetProperty("data");
        Assert.Equal("Guest", me.GetProperty("role").GetString());
        Assert.StartsWith("Sara", me.GetProperty("fullName").GetString());

        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(guest, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/lobby")).StatusCode);
        await using (var hub = BuildHub(guest))
        {
            var state = await JoinAsync(hub, sessionId);
            Assert.False(state.GetProperty("awaitingAdmission").GetBoolean());
            await hub.InvokeAsync("LeaveRoom");
        }

        // Anything outside the room is closed, including endpoints any signed-in user may otherwise call.
        foreach (var url in new[] { "/api/Classes", "/api/Notifications/mine", "/api/LiveSessions/active", "/api/Library" })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(guest, HttpMethod.Get, url)).StatusCode);

        // Guest accounts stay out of the people list.
        var users = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Users"))).GetProperty("data");
        Assert.DoesNotContain(users.EnumerateArray(), u => u.GetProperty("role").GetString() == "Guest");
    }

    [Fact]
    public async Task Guest_cannot_enter_a_locked_room()
    {
        var (_, teacher, sessionId) = await ArrangeSessionAsync();
        var token = await EnableLinkAsync(teacher, sessionId);
        await using var teacherHub = BuildHub(teacher);
        await JoinAsync(teacherHub, sessionId);
        await teacherHub.InvokeAsync("SetLockJoin", true);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PostAsJsonAsync($"/api/LiveSessions/public/{token}/guest", new
{
    firstName = "Late",
    lastName = "Fixture",
    phone = "+12025550123",
    isForeignNational = true,
    phoneCountryCode = "IR"
})).StatusCode);
    }

    private async Task<string> EnableLinkAsync(string teacher, int sessionId)
    {
        var res = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/public-link");
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").GetProperty("token").GetString()!;
    }

    private async Task<(string Director, string Teacher, int SessionId)> ArrangeSessionAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Users?role=Teacher")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();
        var termId = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Terms")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();
        var classId = await PostForIdAsync(director, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"PL {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        return (director, teacher, sessionId);
    }

    private async Task<(string Token, int Id)> CreateStudentAsync(string director)
    {
        var email = $"pl{Guid.NewGuid():N}"[..12] + "@institute.local";
        var id = await PostForIdAsync(director, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Link",
    lastName = "Visitor",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        return (await LoginAsync(email, "Student#12345"), id);
    }

    private static async Task<JsonElement> JoinAsync(HubConnection hub, int sessionId)
    {
        var state = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sub = hub.On<JsonElement>("RoomState", s => state.TrySetResult(s));
        if (hub.State == HubConnectionState.Disconnected)
            await hub.StartAsync();
        await hub.InvokeAsync("JoinRoom", sessionId);
        return await state.Task.WaitAsync(TimeSpan.FromSeconds(8));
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

    private async Task<int> PostForIdAsync(string token, string url, object body)
    {
        var res = await SendAsync(token, HttpMethod.Post, url, body);
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = await JsonAsync(res);
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        else if (method != HttpMethod.Get && method != HttpMethod.Delete)
            req.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage res) =>
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
}
