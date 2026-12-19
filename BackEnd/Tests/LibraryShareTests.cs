using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P076 — Teacher library media share with room state; all peers see the same item.</summary>
public class LibraryShareTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public LibraryShareTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P076_Teacher_share_reaches_student_and_student_cannot_share()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var libraryId = await CreateLibraryItemAsync(teacher, "Shared PDF", "/files/shared-p076.pdf");
        var sessionId = await OpenSessionAsync(teacher, classId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        var sharedOnStudent = new TaskCompletionSource<int>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        studentHub.On<object>("LibraryShared", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            sharedOnStudent.TrySetResult(json.GetProperty("id").GetInt32());
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("ShareLibraryItem", libraryId));

        await teacherHub.InvokeAsync("ShareLibraryItem", libraryId);
        var receivedId = await sharedOnStudent.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(libraryId, receivedId);

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P076_Late_joiner_receives_library_share_state()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var libraryId = await CreateLibraryItemAsync(teacher, "Late join media", "/files/late-p076.pdf");
        var sessionId = await OpenSessionAsync(teacher, classId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("ShareLibraryItem", libraryId);

        await using var studentHub = BuildHub(studentToken);
        var state = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("LibraryShareState", payload =>
        {
            var json = JsonSerializer.SerializeToElement(payload);
            state.TrySetResult(json.GetProperty("id").GetInt32());
        });

        await studentHub.StartAsync();
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        Assert.Equal(libraryId, await state.Task.WaitAsync(TimeSpan.FromSeconds(8)));

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task P076_Teacher_clear_shared_library_notifies_peers()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var libraryId = await CreateLibraryItemAsync(teacher, "Clear me", "/files/clear-p076.pdf");
        var sessionId = await OpenSessionAsync(teacher, classId);
        var studentToken = await LoginAsync(await StudentEmailAsync(director, studentId), "Student#12345");

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        var cleared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("LibraryShareCleared", _ => cleared.TrySetResult());

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("ShareLibraryItem", libraryId);
        await teacherHub.InvokeAsync("ClearSharedLibrary");

        await cleared.Task.WaitAsync(TimeSpan.FromSeconds(8));

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => studentHub.InvokeAsync("ClearSharedLibrary"));

        await teacherHub.InvokeAsync("LeaveRoom");
        await studentHub.InvokeAsync("LeaveRoom");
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

    private async Task<int> CreateLibraryItemAsync(string token, string title, string filePath)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "P076",
            mediaType = 0,
            filePath,
            mimeType = "application/pdf"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private Task<int> OpenSessionAsync(string teacherToken, int classId)
        => TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacherToken, classId);

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"ls{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Library",
    lastName = "Share Student",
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
            title = $"LibS {Guid.NewGuid():N}"[..14],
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
