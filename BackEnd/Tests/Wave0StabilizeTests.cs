using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Features.LiveSessions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class Wave0StabilizeTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public Wave0StabilizeTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public void P011_Production_refuses_default_seed_password()
    {
        Assert.True(LanguageInstitute.Infrastructure.Persistence.DatabaseInitializer.ShouldRefuseUserSeed(
            true, "ChangeMe!123", false));
        Assert.False(LanguageInstitute.Infrastructure.Persistence.DatabaseInitializer.ShouldRefuseUserSeed(
            false, "ChangeMe!123", false));
        Assert.False(LanguageInstitute.Infrastructure.Persistence.DatabaseInitializer.ShouldRefuseUserSeed(
            true, "StrongProd!Pass9", false));
    }

    [Fact]
    public async Task P002_Student_cannot_access_users_admin()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Users");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P002_Director_can_access_users_admin()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Users");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task P003_Duplicate_enroll_returns_409()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);
        var studentId = await CreateStudentAsync(director, $"dup-{Guid.NewGuid():N}@ex.local");

        var first = await EnrollAsync(director, classId, studentId);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await EnrollAsync(director, classId, studentId);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task P004_Eleventh_student_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);

        for (var i = 0; i < 10; i++)
        {
            var sid = await CreateStudentAsync(director, $"cap-{i}-{Guid.NewGuid():N}@ex.local");
            var enrolled = await EnrollAsync(director, classId, sid);
            Assert.Equal(HttpStatusCode.OK, enrolled.StatusCode);
        }

        var extra = await CreateStudentAsync(director, $"cap-11-{Guid.NewGuid():N}@ex.local");
        var eleventh = await EnrollAsync(director, classId, extra);
        Assert.Equal(HttpStatusCode.Conflict, eleventh.StatusCode);
    }

    [Fact]
    public async Task P005_Stranger_join_returns_403()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);
        var sessionId = await OpenSessionAsync(teacher, classId);

        var strangerEmail = $"stranger-{Guid.NewGuid():N}@ex.local";
        await CreateStudentAsync(director, strangerEmail);
        var strangerToken = await LoginAsync(strangerEmail, "Student#12345");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", strangerToken);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P005_Staff_cannot_join_av()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);
        var sessionId = await OpenSessionAsync(teacher, classId);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staff);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P005_Enrolled_student_can_join()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var mine = await GetJsonAsync(teacher, "/api/Classes/mine");
        var classId = mine.GetProperty("data")[0].GetProperty("id").GetInt32();
        var sessionId = await OpenSessionAsync(teacher, classId);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task P006_Join_and_chat_rejected_after_close()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 10);
        var studentId = await FindUserIdAsync(director, "Student");
        var enroll = await EnrollAsync(director, classId, studentId);
        Assert.True(enroll.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict);

        var sessionId = await OpenSessionAsync(teacher, classId);

        using var close = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close");
        close.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        var closed = await _client.SendAsync(close);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);

        using var join = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/join");
        join.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        var joinRes = await _client.SendAsync(join);
        Assert.Equal(HttpStatusCode.Conflict, joinRes.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var chat = await mediator.Send(new SaveChatMessageCommand(sessionId, studentId, "after close"));
        Assert.False(chat.IsSuccess);
        Assert.Equal(409, chat.StatusCode);
    }

    [Fact]
    public async Task P011_Login_flags_must_change_password_for_seed_users()
    {
        var body = await PostJsonAsync("/api/Identity/login", new
        {
            email = "teacher@institute.local",
            password = "ChangeMe!123"
        });
        Assert.True(body.GetProperty("isSuccess").GetBoolean());
        Assert.True(body.GetProperty("data").GetProperty("mustChangePassword").GetBoolean());
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var json = await PostJsonAsync("/api/Identity/login", new { email, password });
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("missing token");
    }

    private async Task<int> FindUserIdAsync(string token, string role)
    {
        var json = await GetJsonAsync(token, $"/api/Users?role={role}");
        return json.GetProperty("data")[0].GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int capacity)
    {
        var termId = await GetLegacyTermIdAsync(token);
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Classes")
        {
            Content = JsonContent.Create(new
            {
                title = $"W0 {Guid.NewGuid():N}"[..20],
                level = "B1",
                termId,
                teacherUserId,
                capacity
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> GetLegacyTermIdAsync(string token)
    {
        var json = await GetJsonAsync(token, "/api/Terms");
        foreach (var t in json.GetProperty("data").EnumerateArray())
        {
            if (t.GetProperty("code").GetString() == "LEGACY")
                return t.GetProperty("id").GetInt32();
        }
        return json.GetProperty("data")[0].GetProperty("id").GetInt32();
    }

    private async Task<int> CreateStudentAsync(string token, string email)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Users")
        {
            Content = JsonContent.Create(new
            {
                email,
                password = "Student#12345",
                fullName = "Test Student",
                role = "Student",
                phone = (string?)null
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private Task<HttpResponseMessage> EnrollAsync(string token, int classId, int studentUserId)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/Classes/{classId}/enroll")
        {
            Content = JsonContent.Create(new { studentUserId })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(req);
    }

    private async Task<int> OpenSessionAsync(string token, int classId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/LiveSessions/open")
        {
            Content = JsonContent.Create(new { classId })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<JsonElement> GetJsonAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task<JsonElement> PostJsonAsync(string url, object body)
    {
        var res = await _client.PostAsJsonAsync(url, body);
        var text = await res.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement;
    }
}
