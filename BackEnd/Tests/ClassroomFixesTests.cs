using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.LiveSessions;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>Class chat history for newcomers, the teacher talking to all breakout groups, and class recordings.</summary>
public class ClassroomFixesTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public ClassroomFixesTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Chat_said_before_someone_joins_reaches_them_on_entry()
    {
        var (teacher, _, sessionId, students) = await OpenClassAsync(1);
        await using var teacherHub = BuildHub(teacher);
        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("SendChat", "Welcome to class");
        await teacherHub.InvokeAsync("SendChat", "Open page 12");

        await using var studentHub = BuildHub(students[0].Token);
        var history = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("ChatHistory", payload => history.TrySetResult(JsonSerializer.SerializeToElement(payload)));
        await studentHub.StartAsync();
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        var messages = (await history.Task.WaitAsync(TimeSpan.FromSeconds(8))).EnumerateArray().ToList();
        Assert.Equal(["Welcome to class", "Open page 12"], messages.Select(m => m.GetProperty("body").GetString()));
        Assert.All(messages, m => Assert.Equal(sessionId, m.GetProperty("liveSessionId").GetInt32()));

        await studentHub.InvokeAsync("LeaveRoom");
        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Teacher_talks_to_all_breakout_groups_until_joining_one()
    {
        var (teacher, _, sessionId, students) = await OpenClassAsync(2);
        await using var teacherHub = BuildHub(teacher);
        await using var s1 = BuildHub(students[0].Token);
        await using var s2 = BuildHub(students[1].Token);
        JsonElement? last = null;
        s1.On<object>("BreakoutChanged", payload => last = JsonSerializer.SerializeToElement(payload));
        foreach (var hub in new[] { teacherHub, s1, s2 })
        {
            await hub.StartAsync();
            await hub.InvokeAsync("JoinRoom", sessionId);
        }

        await teacherHub.InvokeAsync("StartBreakoutGroups", 2, 0, null, null);
        await teacherHub.InvokeAsync("SetTeacherBreakoutFocus", 1);
        await teacherHub.InvokeAsync("SetTeacherBreakoutBroadcast", true);
        await WaitUntilAsync(() => last?.GetProperty("teacherBroadcast").GetBoolean() == true);
        Assert.Equal(JsonValueKind.Null, last!.Value.GetProperty("teacherFocusGroup").ValueKind);

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => s2.InvokeAsync("SetTeacherBreakoutBroadcast", false));
        Assert.Contains("Teacher", ex.Message, StringComparison.OrdinalIgnoreCase);

        await teacherHub.InvokeAsync("SetTeacherBreakoutFocus", 2);
        await WaitUntilAsync(() => last?.GetProperty("teacherFocusGroup").ValueKind == JsonValueKind.Number);
        Assert.False(last!.Value.GetProperty("teacherBroadcast").GetBoolean());

        foreach (var hub in new[] { s1, s2, teacherHub })
            await hub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Recording_parts_are_saved_streamed_to_the_teacher_and_kept_when_the_class_closes()
    {
        var (teacher, _, sessionId, students) = await OpenClassAsync(1);

        var started = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recordings",
            JsonContent.Create(new { mimeType = "video/webm;codecs=vp9,opus" }));
        Assert.Equal(HttpStatusCode.OK, started.Status);
        var recordingId = started.Data.GetProperty("recording").GetProperty("id").GetInt32();
        Assert.Equal("Pending", started.Data.GetProperty("session").GetProperty("recordingStatus").GetString());

        byte[] first = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        Assert.Equal(10, (await PutChunkAsync(teacher, sessionId, recordingId, 0, first)).Data.GetProperty("sizeBytes").GetInt64());
        // The same part again (its response was lost): nothing is duplicated.
        Assert.Equal(10, (await PutChunkAsync(teacher, sessionId, recordingId, 0, first)).Data.GetProperty("sizeBytes").GetInt64());
        // A gap is refused, so the file never has a hole.
        Assert.Equal(HttpStatusCode.Conflict, (await PutChunkAsync(teacher, sessionId, recordingId, 50, [1])).Status);
        Assert.Equal(15, (await PutChunkAsync(teacher, sessionId, recordingId, 10, [11, 12, 13, 14, 15])).Data.GetProperty("sizeBytes").GetInt64());
        // Only the teacher who started it may add to it.
        Assert.Equal(HttpStatusCode.Forbidden, (await PutChunkAsync(students[0].Token, sessionId, recordingId, 15, [1])).Status);

        var finished = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recordings/{recordingId}/finish",
            JsonContent.Create(new { durationSeconds = 12 }));
        var rec = finished.Data.GetProperty("recording");
        Assert.Equal("Available", rec.GetProperty("status").GetString());
        Assert.Equal(15, rec.GetProperty("sizeBytes").GetInt64());
        Assert.Equal(12, rec.GetProperty("durationSeconds").GetInt32());
        Assert.Equal("Available", finished.Data.GetProperty("session").GetProperty("recordingStatus").GetString());

        // Streamed with range support (seeking in the player).
        using (var ranged = new HttpRequestMessage(HttpMethod.Get, $"/api/Recordings/{recordingId}/file"))
        {
            ranged.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
            ranged.Headers.Range = new RangeHeaderValue(2, 5);
            var res = await _client.SendAsync(ranged);
            Assert.Equal(HttpStatusCode.PartialContent, res.StatusCode);
            Assert.Equal("video/webm", res.Content.Headers.ContentType?.MediaType);
            Assert.Equal(new byte[] { 3, 4, 5, 6 }, await res.Content.ReadAsByteArrayAsync());
        }
        using (var asStudent = new HttpRequestMessage(HttpMethod.Get, $"/api/Recordings/{recordingId}/file"))
        {
            asStudent.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students[0].Token);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(asStudent)).StatusCode);
        }

        // The class can be recorded again; closing the class keeps what was uploaded of the open one.
        var again = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recordings",
            JsonContent.Create(new { mimeType = "video/webm" }));
        Assert.Equal(HttpStatusCode.OK, again.Status);
        var secondId = again.Data.GetProperty("recording").GetProperty("id").GetInt32();
        await PutChunkAsync(teacher, sessionId, secondId, 0, [9, 9, 9, 9, 9, 9, 9]);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", JsonContent.Create(new { }))).Status);

        var list = (await SendAsync(teacher, HttpMethod.Get, "/api/Recordings", null)).Data.EnumerateArray().ToList();
        var mine = list.Where(r => r.GetProperty("sessionId").GetInt32() == sessionId).ToList();
        Assert.Equal(2, mine.Count);
        var second = mine.Single(r => r.GetProperty("id").GetInt32() == secondId);
        Assert.Equal("Available", second.GetProperty("status").GetString());
        Assert.Equal(7, second.GetProperty("sizeBytes").GetInt64());
        Assert.Contains("closed", second.GetProperty("failureReason").GetString() ?? "", StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(teacher, HttpMethod.Delete, $"/api/Recordings/{recordingId}", null)).Status);
        var after = (await SendAsync(teacher, HttpMethod.Get, "/api/Recordings", null)).Data.EnumerateArray();
        Assert.DoesNotContain(after, r => r.GetProperty("id").GetInt32() == recordingId);
    }

    [Fact]
    public async Task Recording_whose_recorder_went_silent_is_ended_with_what_was_saved()
    {
        var (teacher, _, sessionId, _) = await OpenClassAsync(0);
        var started = await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/recordings",
            JsonContent.Create(new { mimeType = "video/webm" }));
        Assert.Equal(HttpStatusCode.OK, started.Status);
        var recordingId = started.Data.GetProperty("recording").GetProperty("id").GetInt32();
        await PutChunkAsync(teacher, sessionId, recordingId, 0, [1, 2, 3, 4]);

        // Parts still arriving: left alone.
        Assert.DoesNotContain(await SweepSilentRecordingsAsync(DateTime.UtcNow), e => e.Session.Id == sessionId);

        // The teacher closed the tab: no part for longer than the recorder retries one.
        var later = DateTime.UtcNow + LiveSessionAutoClose.RecorderSilence + TimeSpan.FromSeconds(5);
        var ended = Assert.Single(await SweepSilentRecordingsAsync(later), e => e.Session.Id == sessionId);
        Assert.Equal("Available", ended.Session.RecordingStatus);
        var rec = (await SendAsync(teacher, HttpMethod.Get, "/api/Recordings", null)).Data.EnumerateArray()
            .Single(r => r.GetProperty("id").GetInt32() == recordingId);
        Assert.Equal("Available", rec.GetProperty("status").GetString());
        Assert.Equal(4, rec.GetProperty("sizeBytes").GetInt64());
        Assert.Contains("stopped sending", rec.GetProperty("failureReason").GetString() ?? "");
        // Once ended, the next sweep has nothing to do.
        Assert.DoesNotContain(await SweepSilentRecordingsAsync(later), e => e.Session.Id == sessionId);
    }

    // ─── helpers ────────────────────────────────────────────────────────────

    private async Task<List<LiveSessionAutoClose.EndedRecording>> SweepSilentRecordingsAsync(DateTime nowUtc)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await LiveSessionAutoClose.FinishSilentRecordingsAsync(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<IRecordingFileStore>(),
            nowUtc);
    }

    private async Task<(string Teacher, int TeacherId, int SessionId, List<(int Id, string Token)> Students)> OpenClassAsync(int studentCount)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var students = new List<(int, string)>();
        for (var i = 0; i < studentCount; i++)
        {
            var id = await CreateStudentAsync(director);
            using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = id });
            (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
            var email = (await GetJsonAsync(director, $"/api/Users/{id}")).GetProperty("data").GetProperty("email").GetString()!;
            students.Add((id, await LoginAsync(email, "Student#12345")));
        }
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        return (teacher, teacherId, sessionId, students);
    }

    private Task<(HttpStatusCode Status, JsonElement Data)> PutChunkAsync(string token, int sessionId, int recordingId, long offset, byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return SendAsync(token, HttpMethod.Put, $"/api/LiveSessions/{sessionId}/recordings/{recordingId}/chunk?offset={offset}", content);
    }

    private async Task<(HttpStatusCode Status, JsonElement Data)> SendAsync(string token, HttpMethod method, string url, HttpContent? content)
    {
        using var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        var data = default(JsonElement);
        if (!string.IsNullOrWhiteSpace(text)
            && JsonDocument.Parse(text).RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("data", out var d))
            data = d.Clone();
        return (res.StatusCode, data);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(8);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
                throw new TimeoutException("Condition not met in time.");
            await Task.Delay(50);
        }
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"cf{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Class",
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Fix {Guid.NewGuid():N}"[..14],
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
