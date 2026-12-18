using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// P098 — automated proxy for a 3-class end-to-end pilot (PRODUCT §8 nine steps).
/// Field sign-off of three live institute classes stays in PILOT_P098.md (ops).
/// </summary>
public class PilotP098Tests : IClassFixture<InstituteApiFactory>
{
    private const int ClassCount = 3;
    private const decimal Tuition = 100_000m;

    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public PilotP098Tests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact(Timeout = 180000)]
    public async Task P098_Three_classes_complete_product_nine_steps()
    {
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(staff, "Teacher");
        var termId = await CreateTermAsync(staff);

        var classIds = new List<int>(ClassCount);
        var completed = 0;

        for (var i = 0; i < ClassCount; i++)
        {
            // 1 — Staff creates student
            var student = await CreateStudentAsync(staff, $"Pilot {i + 1}");
            var studentToken = await LoginAsync(student.Email, "Student#12345");

            // 2 — Placement recommends a level
            var level = await CompletePlacementAsync(studentToken);
            Assert.Equal("C2", level);

            // 3 — Term + Class enroll + Invoice
            var classId = await CreateClassAsync(staff, teacherId, termId, level, i);
            classIds.Add(classId);
            var enrollmentId = await EnrollAsync(staff, classId, student.Id);
            await PutFeeAsync(staff, classId, Tuition);
            var invoiceId = await IssueInvoiceAsync(staff, enrollmentId);

            // 4 — Payment recorded
            using var pay = AuthedJson(staff, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
            {
                amount = Tuition,
                method = "Cash",
                referenceCode = $"P098-{i + 1}"
            });
            var payRes = await _client.SendAsync(pay);
            payRes.EnsureSuccessStatusCode();
            Assert.Equal("Paid", JsonDocument.Parse(await payRes.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("status").GetString());

            // 5 — Student calendar + materials
            var occurrenceIds = await GenerateOccurrencesAsync(staff, classId);
            Assert.True(occurrenceIds.Count >= 1);
            var from = DateTime.UtcNow.AddMonths(-1).ToString("o");
            var to = DateTime.UtcNow.AddMonths(4).ToString("o");
            var calendar = await GetJsonAsync(
                studentToken,
                $"/api/Occurrences/mine?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}");
            Assert.Contains(
                calendar.GetProperty("data").EnumerateArray(),
                o => o.GetProperty("classId").GetInt32() == classId);

            var moduleId = await CreateModuleAsync(teacher, classId, $"Week 1 class {i + 1}");
            using var publish = AuthedJson(teacher, HttpMethod.Put, $"/api/Modules/{moduleId}", new
            {
                title = $"Week 1 class {i + 1}",
                isPublished = true
            });
            (await _client.SendAsync(publish)).EnsureSuccessStatusCode();
            var libraryId = await CreateLibraryItemAsync(teacher, $"Pack {i + 1}", $"/files/p098-{i + 1}.pdf");
            using var link = AuthedJson(teacher, HttpMethod.Post, $"/api/Modules/{moduleId}/items/library", new
            {
                libraryItemId = libraryId
            });
            (await _client.SendAsync(link)).EnsureSuccessStatusCode();
            var path = await GetJsonAsync(studentToken, $"/api/Modules/learning-path?classId={classId}");
            Assert.True(path.GetProperty("data").GetArrayLength() >= 1);

            // 6 — Teacher starts session; student + teacher Join hub
            var sessionId = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(
                _client, teacher, classId, occurrenceIds[0]);
            await JoinHubAsync(teacher, studentToken, sessionId);
            using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", null);
            (await _client.SendAsync(close)).EnsureSuccessStatusCode();

            // 7 — Attendance
            foreach (var occurrenceId in occurrenceIds)
            {
                using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new
                {
                    occurrenceId,
                    studentUserId = student.Id,
                    status = "Present"
                });
                (await _client.SendAsync(mark)).EnsureSuccessStatusCode();
            }

            // 8 — Assignment given, submitted, graded
            using var createHw = AuthedJson(teacher, HttpMethod.Post, "/api/Assignments", new
            {
                classId,
                title = $"Pilot essay {i + 1}",
                instructions = "Write 80 words.",
                dueAtUtc = DateTime.UtcNow.AddDays(5),
                maxScore = 10,
                submissionType = 1,
                allowLate = false,
                moduleId
            });
            var hwRes = await _client.SendAsync(createHw);
            hwRes.EnsureSuccessStatusCode();
            var assignmentId = JsonDocument.Parse(await hwRes.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("id").GetInt32();
            using var submit = AuthedJson(studentToken, HttpMethod.Post,
                $"/api/Assignments/{assignmentId}/submission/submit",
                new { bodyText = $"P098 class {i + 1} essay." });
            var submitRes = await _client.SendAsync(submit);
            submitRes.EnsureSuccessStatusCode();
            var submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("id").GetInt32();
            using var grade = AuthedJson(teacher, HttpMethod.Post,
                $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
                new { score = 10, feedback = "Pilot complete." });
            (await _client.SendAsync(grade)).EnsureSuccessStatusCode();

            // 9 — Certificate (attendance) for this class
            using var issueCert = AuthedJson(staff, HttpMethod.Post, "/api/Certificates/attendance",
                new { enrollmentId });
            var certRes = await _client.SendAsync(issueCert);
            certRes.EnsureSuccessStatusCode();
            Assert.StartsWith("ATT-", JsonDocument.Parse(await certRes.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("serialNumber").GetString());

            completed++;
        }

        Assert.Equal(ClassCount, completed);
        Assert.Equal(ClassCount, classIds.Distinct().Count());

        // 9 — Director report for the pilot term
        var dash = await GetJsonAsync(director, $"/api/DirectorDashboard?termId={termId}");
        var data = dash.GetProperty("data");
        Assert.Equal(ClassCount, data.GetProperty("capacity").GetProperty("classCount").GetInt32());
        Assert.Equal(ClassCount, data.GetProperty("capacity").GetProperty("activeSeats").GetInt32());
        Assert.Equal(0, data.GetProperty("collections").GetProperty("remaining").GetDecimal());
        Assert.Equal(ClassCount * Tuition, data.GetProperty("collections").GetProperty("paidTotal").GetDecimal());

        Console.WriteLine(
            "P098_PILOT_REPORT " +
            JsonSerializer.Serialize(new
            {
                phase = "P098",
                classes = ClassCount,
                nineStepsComplete = completed,
                termId,
                environment = "InstituteApiFactory"
            }));
    }

    [Fact]
    public void P098_Pilot_report_document_lists_nine_product_steps()
    {
        var path = FindRepoFile("PILOT_P098.md");
        Assert.True(File.Exists(path), "Missing PILOT_P098.md");
        var text = File.ReadAllText(path);
        Assert.Contains("PRODUCT", text, StringComparison.Ordinal);
        Assert.Contains("Staff", text, StringComparison.Ordinal);
        Assert.Contains("Placement", text, StringComparison.Ordinal);
        Assert.Contains("Invoice", text, StringComparison.Ordinal);
        Assert.Contains("Join", text, StringComparison.Ordinal);
        Assert.Contains("Certificate", text, StringComparison.Ordinal);
        Assert.Contains("PilotP098Tests", text, StringComparison.Ordinal);
        Assert.Contains("Gate F", text, StringComparison.Ordinal);
    }

    private async Task JoinHubAsync(string teacherToken, string studentToken, int sessionId)
    {
        await using var teacherHub = BuildHub(teacherToken);
        await using var studentHub = BuildHub(studentToken);
        var teacherState = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var studentState = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        teacherHub.On<object>("RoomState", _ => teacherState.TrySetResult(true));
        studentHub.On<object>("RoomState", _ => studentState.TrySetResult(true));
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await teacherState.Task.WaitAsync(TimeSpan.FromSeconds(8));
        await studentState.Task.WaitAsync(TimeSpan.FromSeconds(8));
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

    private async Task<string> CompletePlacementAsync(string studentToken)
    {
        var list = await GetJsonAsync(studentToken, "/api/Placement");
        Assert.True(list.GetProperty("data").GetArrayLength() >= 1);
        var testId = list.GetProperty("data")[0].GetProperty("id").GetInt32();
        var detail = await GetJsonAsync(studentToken, $"/api/Placement/{testId}");
        var questions = detail.GetProperty("data").GetProperty("questions").EnumerateArray().ToList();
        var answers = questions.Select(q =>
        {
            var prompt = q.GetProperty("prompt").GetString() ?? "";
            var choices = q.GetProperty("choices").EnumerateArray().ToList();
            var correctText = prompt switch
            {
                var p when p.Contains("every day") => "goes",
                var p when p.Contains("2019") => "since",
                var p when p.Contains("nevertheless") => "however",
                _ => "Future perfect"
            };
            var choice = choices.First(c => c.GetProperty("text").GetString() == correctText);
            return new
            {
                questionId = q.GetProperty("id").GetInt32(),
                choiceId = choice.GetProperty("id").GetInt32()
            };
        }).ToList();
        using var submit = AuthedJson(studentToken, HttpMethod.Post, $"/api/Placement/{testId}/attempts", new { answers });
        var res = await _client.SendAsync(submit);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("recommendedLevel").GetString()!;
    }

    private async Task<List<int>> GenerateOccurrencesAsync(string token, int classId)
    {
        var slot = TestOccurrenceHelper.NextScheduleSlot();
        using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = slot.DayOfWeek,
            startTime = slot.StartTime,
            endTime = slot.EndTime
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();
        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();
        var list = await GetJsonAsync(token, $"/api/Occurrences?classId={classId}");
        return list.GetProperty("data").EnumerateArray()
            .Select(o => o.GetProperty("id").GetInt32())
            .ToList();
    }

    private async Task<int> CreateTermAsync(string token)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3));
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = $"Pilot {suffix}",
            code = $"P8{suffix}"[..10],
            startDate = start.ToString("yyyy-MM-dd"),
            endDate = end.ToString("yyyy-MM-dd")
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int termId, string level, int index)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"P8 {index + 1} {Guid.NewGuid():N}"[..14],
            level,
            termId,
            teacherUserId,
            capacity = 10
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        var res = await _client.SendAsync(enroll);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task PutFeeAsync(string token, int classId, decimal amount)
    {
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "P098 tuition",
            amount
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
    }

    private async Task<int> IssueInvoiceAsync(string token, int enrollmentId)
    {
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateModuleAsync(string token, int classId, string title)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Modules", new { classId, title });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateLibraryItemAsync(string token, string title, string filePath)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Library", new
        {
            title,
            description = "P098",
            mediaType = 0,
            filePath,
            mimeType = "application/pdf"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token, string name)
    {
        var email = $"p98{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = (name).Split(' ', 2)[0],
    lastName = (name).Contains(' ') ? (name)[((name).IndexOf(' ') + 1)..] : "Fixture",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (id, email);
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

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object? body)
    {
        var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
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
