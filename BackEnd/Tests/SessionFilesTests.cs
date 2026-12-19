using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Files panel of the live room: anyone in the class uploads, only the teacher removes, and the
/// teacher's synced playback reaches late joiners at the current position.
/// </summary>
public class SessionFilesTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public SessionFilesTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Student_uploads_large_video_everyone_sees_it_and_only_teacher_removes_it()
    {
        var (director, teacher, classId, sessionId) = await ArrangeSessionAsync();
        var student = await CreateStudentAsync(director, classId);

        // Above Kestrel's 30 MB default, below the 100 MB class limit.
        var upload = await UploadAsync(student, sessionId, "lesson.mp4", "video/mp4", 31 * 1024 * 1024);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var file = (await JsonAsync(upload)).GetProperty("data");
        var fileId = file.GetProperty("id").GetInt32();
        Assert.Equal("Video", file.GetProperty("mediaType").GetString());
        Assert.Equal("lesson", file.GetProperty("title").GetString());

        var teacherList = await ListAsync(teacher, sessionId);
        Assert.Contains(teacherList, f => f.GetProperty("id").GetInt32() == fileId);
        var download = await SendAsync(student, HttpMethod.Get, $"/api/Library/{fileId}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(student, HttpMethod.Delete, $"/api/LiveSessions/{sessionId}/files/{fileId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(teacher, HttpMethod.Delete, $"/api/LiveSessions/{sessionId}/files/{fileId}")).StatusCode);
        Assert.DoesNotContain(await ListAsync(student, sessionId), f => f.GetProperty("id").GetInt32() == fileId);
    }

    [Fact]
    public async Task File_names_with_spaces_and_persian_letters_download()
    {
        var (_, teacher, _, sessionId) = await ArrangeSessionAsync();
        var upload = await UploadAsync(teacher, sessionId, "Farhad - دیالوگ فرودگاه.mp3", "audio/mpeg", 4096);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var fileId = (await JsonAsync(upload)).GetProperty("data").GetProperty("id").GetInt32();

        var download = await SendAsync(teacher, HttpMethod.Get, $"/api/Library/{fileId}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(4096, (await download.Content.ReadAsByteArrayAsync()).Length);
    }

    [Theory]
    [InlineData("/uploads/library/a b - دیالوگ.mp3", "uploads|library|a b - دیالوگ.mp3")]
    [InlineData("https://example.com/uploads/library/a%20b.mp3", "uploads|library|a b.mp3")]
    [InlineData("/uploads/../appsettings.json", null)]
    public void Stored_paths_map_to_the_file_on_disk(string filePath, string? expected)
    {
        // On Linux "/uploads/..." also parses as a file:// URI; its escaped AbsolutePath (%20) used to 404.
        var segments = Api.LibraryFileStore.RelativeSegments(filePath);
        Assert.Equal(expected, segments is null ? null : string.Join('|', segments));
    }

    [Fact]
    public async Task Public_link_guest_can_upload_and_open_class_files_but_strangers_cannot()
    {
        var (director, teacher, _, sessionId) = await ArrangeSessionAsync();
        var guest = await CreateStudentAsync(director, classId: null);
        var stranger = await CreateStudentAsync(director, classId: null);

        var teacherUpload = await UploadAsync(teacher, sessionId, "dialogue.mp3", "audio/mpeg", 2048);
        var fileId = (await JsonAsync(teacherUpload)).GetProperty("data").GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(stranger, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/files")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(stranger, sessionId, "x.mp3", "audio/mpeg", 10)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(stranger, HttpMethod.Get, $"/api/Library/{fileId}/download")).StatusCode);
        // Signed out or expired token: 401 so the BFF refreshes the session and retries the player's request.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/api/Library/{fileId}/download")).StatusCode);

        // Players ask for byte ranges; the uploader gets the audio back as a partial response.
        using (var range = new HttpRequestMessage(HttpMethod.Get, $"/api/Library/{fileId}/download"))
        {
            range.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
            range.Headers.Range = new RangeHeaderValue(0, null);
            var partial = await _client.SendAsync(range);
            Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
            Assert.Equal("audio/mpeg", partial.Content.Headers.ContentType?.MediaType);
        }

        var token = (await JsonAsync(await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/public-link")))
            .GetProperty("data").GetProperty("token").GetString();
        (await SendAsync(guest, HttpMethod.Post, $"/api/LiveSessions/public/{token}/join")).EnsureSuccessStatusCode();

        Assert.Contains(await ListAsync(guest, sessionId), f => f.GetProperty("id").GetInt32() == fileId);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(guest, HttpMethod.Get, $"/api/Library/{fileId}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(guest, sessionId, "notes.pdf", "application/pdf", 512)).StatusCode);
    }

    [Fact]
    public async Task Late_joiner_gets_synced_playback_at_the_current_position()
    {
        var (director, teacher, classId, sessionId) = await ArrangeSessionAsync();
        var student = await CreateStudentAsync(director, classId);
        var fileId = (await JsonAsync(await UploadAsync(teacher, sessionId, "story.mp3", "audio/mpeg", 4096)))
            .GetProperty("data").GetProperty("id").GetInt32();

        await using var teacherHub = BuildHub(teacher);
        await JoinAsync(teacherHub, sessionId);
        await teacherHub.InvokeAsync("StartClassroomMedia", fileId);
        await teacherHub.InvokeAsync("SetClassroomMediaPlayback", "play", 10d, 1L);
        await Task.Delay(1500);

        await using var studentHub = BuildHub(student);
        var started = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<JsonElement>("ClassroomMediaStarted", p => started.TrySetResult(p));
        studentHub.On<JsonElement>("ClassroomMediaPlaybackState", p => playback.TrySetResult(p));
        await JoinAsync(studentHub, sessionId);

        Assert.Equal(fileId, (await started.Task.WaitAsync(TimeSpan.FromSeconds(8))).GetProperty("id").GetInt32());
        var state = await playback.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("play", state.GetProperty("action").GetString());
        Assert.True(state.GetProperty("position").GetDouble() >= 11, state.ToString());

        // Removing the file stops it for the room.
        var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On("ClassroomMediaStopped", () => stopped.TrySetResult(true));
        (await SendAsync(teacher, HttpMethod.Delete, $"/api/LiveSessions/{sessionId}/files/{fileId}")).EnsureSuccessStatusCode();
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(8));
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, int sessionId, string fileName, string mime, int bytes)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(new byte[bytes]);
        content.Headers.ContentType = new MediaTypeHeaderValue(mime);
        form.Add(content, "file", fileName);
        form.Add(new StringContent(Path.GetFileNameWithoutExtension(fileName)), "title");
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/LiveSessions/{sessionId}/files") { Content = form };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<List<JsonElement>> ListAsync(string token, int sessionId)
    {
        var res = await SendAsync(token, HttpMethod.Get, $"/api/LiveSessions/{sessionId}/files");
        res.EnsureSuccessStatusCode();
        return (await JsonAsync(res)).GetProperty("data").EnumerateArray().ToList();
    }

    private async Task<(string Director, string Teacher, int ClassId, int SessionId)> ArrangeSessionAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Users?role=Teacher")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();
        var termId = (await JsonAsync(await SendAsync(director, HttpMethod.Get, "/api/Terms")))
            .GetProperty("data")[0].GetProperty("id").GetInt32();
        var classId = await PostForIdAsync(director, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"SF {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        return (director, teacher, classId, sessionId);
    }

    private async Task<string> CreateStudentAsync(string director, int? classId)
    {
        var email = $"sf{Guid.NewGuid():N}"[..12] + "@institute.local";
        var id = await PostForIdAsync(director, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Files",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        if (classId is int cid)
            (await SendAsync(director, HttpMethod.Post, $"/api/Classes/{cid}/enroll", new { studentUserId = id })).EnsureSuccessStatusCode();
        return await LoginAsync(email, "Student#12345");
    }

    private static async Task JoinAsync(HubConnection hub, int sessionId)
    {
        var state = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sub = hub.On<JsonElement>("RoomState", _ => state.TrySetResult(true));
        await hub.StartAsync();
        await hub.InvokeAsync("JoinRoom", sessionId);
        await state.Task.WaitAsync(TimeSpan.FromSeconds(8));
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
