using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Redesign (round 2) — endpoints behind the rebuilt dashboard pages: quiz builder (draft/publish, add/remove
/// questions, results), question bank edit/delete/usage, student-scoped invoice PDFs, list stats for assignments
/// and classes, the term revenue breakdown, recent placement attempts and the SessionEnded broadcast.
/// </summary>
public class RedesignManagementTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private const string StudentPw = "Student#12345";
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public RedesignManagementTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Quiz_builder_draft_publish_add_remove_and_results()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        var created = await SendAsync(teacher, HttpMethod.Post, "/api/Quizzes", new
        {
            classId,
            title = "Unit 7 check",
            maxScore = 10,
            isPublished = false,
            questions = new[]
            {
                new
                {
                    prompt = "Have your ___ ready at the gate.",
                    type = 0,
                    sortOrder = 1,
                    choices = new[]
                    {
                        new { text = "boarding pass", isCorrect = true, sortOrder = 0 },
                        new { text = "jet lag", isCorrect = false, sortOrder = 1 }
                    }
                }
            }
        });
        var quizId = created.GetProperty("data").GetProperty("id").GetInt32();
        Assert.False(created.GetProperty("data").GetProperty("isPublished").GetBoolean());

        // Drafts are invisible to students.
        var studentList = await GetJsonAsync(student, $"/api/Quizzes?classId={classId}");
        Assert.DoesNotContain(studentList.GetProperty("data").EnumerateArray(), q => q.GetProperty("id").GetInt32() == quizId);

        var added = await SendAsync(teacher, HttpMethod.Post, $"/api/Quizzes/{quizId}/questions", new
        {
            prompt = "A layover is a stop between two flights.",
            type = 1,
            sortOrder = 0,
            choices = new[]
            {
                new { text = "درست", isCorrect = true, sortOrder = 0 },
                new { text = "نادرست", isCorrect = false, sortOrder = 1 }
            }
        });
        var questions = added.GetProperty("data").GetProperty("questions");
        Assert.Equal(2, questions.GetArrayLength());

        // Remove the second one while nobody has answered, then add it back.
        var secondId = questions[1].GetProperty("id").GetInt32();
        var removed = await SendAsync(teacher, HttpMethod.Delete, $"/api/Quizzes/{quizId}/questions/{secondId}", null);
        Assert.Equal(1, removed.GetProperty("data").GetProperty("questions").GetArrayLength());

        var published = await SendAsync(teacher, HttpMethod.Put, $"/api/Quizzes/{quizId}/publish", new { isPublished = true });
        Assert.True(published.GetProperty("data").GetProperty("isPublished").GetBoolean());

        // Students cannot use the builder endpoints.
        var forbidden = await RawAsync(student, HttpMethod.Put, $"/api/Quizzes/{quizId}/publish", new { isPublished = false });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var detail = await GetJsonAsync(student, $"/api/Quizzes/{quizId}");
        var q = detail.GetProperty("data").GetProperty("questions")[0];
        var correct = q.GetProperty("choices").EnumerateArray().First(c => c.GetProperty("text").GetString() == "boarding pass");
        await SendAsync(student, HttpMethod.Post, $"/api/Quizzes/{quizId}/attempts", new
        {
            answers = new[] { new { questionId = q.GetProperty("id").GetInt32(), choiceId = correct.GetProperty("id").GetInt32() } }
        });

        var results = await GetJsonAsync(teacher, $"/api/Quizzes/{quizId}/results");
        var data = results.GetProperty("data");
        Assert.Equal(1, data.GetProperty("completedCount").GetInt32());
        Assert.Equal(100.0, data.GetProperty("averagePercent").GetDouble());
        Assert.Equal(0, data.GetProperty("notTaken").GetArrayLength());

        var teacherList = await GetJsonAsync(teacher, $"/api/Quizzes?classId={classId}");
        var row = teacherList.GetProperty("data").EnumerateArray().First(x => x.GetProperty("id").GetInt32() == quizId);
        Assert.Equal(1, row.GetProperty("attemptCount").GetInt32());

        // Once answered, questions are locked so scores stay consistent.
        var locked = await RawAsync(teacher, HttpMethod.Delete, $"/api/Quizzes/{quizId}/questions/{q.GetProperty("id").GetInt32()}", null);
        Assert.Equal(HttpStatusCode.BadRequest, locked.StatusCode);
    }

    [Fact]
    public async Task Question_bank_update_delete_usage_and_author_rule()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);

        var created = await SendAsync(director, HttpMethod.Post, "/api/QuestionBank", new
        {
            prompt = "She has been working here ___ 2022.",
            type = 0,
            levelCode = "B1",
            choices = new[]
            {
                new { text = "for", isCorrect = false, sortOrder = 0 },
                new { text = "since", isCorrect = true, sortOrder = 1 }
            }
        });
        var id = created.GetProperty("data").GetProperty("id").GetInt32();

        var updated = await SendAsync(director, HttpMethod.Put, $"/api/QuestionBank/{id}", new
        {
            prompt = "She has worked here ___ 2022.",
            type = 0,
            levelCode = "B1+",
            choices = new[]
            {
                new { text = "for", isCorrect = false, sortOrder = 0 },
                new { text = "since", isCorrect = true, sortOrder = 1 },
                new { text = "from", isCorrect = false, sortOrder = 2 }
            }
        });
        Assert.Equal("B1+", updated.GetProperty("data").GetProperty("levelCode").GetString());
        Assert.Equal(3, updated.GetProperty("data").GetProperty("choices").GetArrayLength());

        // A teacher who is not the author cannot change a staff question.
        var denied = await RawAsync(teacher, HttpMethod.Delete, $"/api/QuestionBank/{id}", null);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var list = await GetJsonAsync(director, "/api/QuestionBank?level=B1%2B");
        var item = list.GetProperty("data").EnumerateArray().First(x => x.GetProperty("id").GetInt32() == id);
        Assert.Equal(0, item.GetProperty("usageCount").GetInt32());

        await SendAsync(director, HttpMethod.Delete, $"/api/QuestionBank/{id}", null);
        list = await GetJsonAsync(director, "/api/QuestionBank?level=B1%2B");
        Assert.DoesNotContain(list.GetProperty("data").EnumerateArray(), x => x.GetProperty("id").GetInt32() == id);
    }

    [Fact]
    public async Task Student_invoice_pdf_is_scoped_to_its_owner()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        await SendAsync(director, HttpMethod.Put, "/api/FeePlans", new { classId, title = "Term fee", amount = 18000000m });

        var ownerId = await CreateStudentAsync(director);
        var otherId = await CreateStudentAsync(director);
        var enrollmentId = await EnrollAndGetIdAsync(director, classId, ownerId);
        var issued = await SendAsync(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var invoiceId = issued.GetProperty("data").GetProperty("id").GetInt32();

        var owner = await LoginAsync(await StudentEmailAsync(director, ownerId), StudentPw);
        var other = await LoginAsync(await StudentEmailAsync(director, otherId), StudentPw);

        var policy = await GetJsonAsync(owner, "/api/Invoices/mine/policy");
        Assert.Equal(JsonValueKind.False, policy.GetProperty("data").GetProperty("onlineGatewayEnabled").ValueKind);

        var pdf = await RawAsync(owner, HttpMethod.Get, $"/api/Invoices/mine/{invoiceId}/invoice.pdf", null);
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

        var foreign = await RawAsync(other, HttpMethod.Get, $"/api/Invoices/mine/{invoiceId}/invoice.pdf", null);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        // Staff-only routes stay closed to students.
        var staffRoute = await RawAsync(owner, HttpMethod.Get, $"/api/Invoices/{invoiceId}/invoice.pdf", null);
        Assert.Equal(HttpStatusCode.Forbidden, staffRoute.StatusCode);

        // The debtors page gets the student's phone on the invoice row.
        var list = await GetJsonAsync(director, $"/api/Invoices?classId={classId}");
        Assert.True(list.GetProperty("data")[0].TryGetProperty("studentPhone", out _));
    }

    [Fact]
    public async Task List_stats_for_assignments_classes_and_term_revenue()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);

        var assignment = await SendAsync(teacher, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "Writing · My last holiday",
            instructions = "120 words",
            dueAtUtc = DateTime.UtcNow.AddDays(3),
            maxScore = 20,
            submissionType = 1,
            allowLate = true,
            moduleId = (int?)null
        });
        var assignmentId = assignment.GetProperty("data").GetProperty("id").GetInt32();

        var list = await GetJsonAsync(teacher, $"/api/Assignments?classId={classId}");
        var row = list.GetProperty("data").EnumerateArray().First(a => a.GetProperty("id").GetInt32() == assignmentId);
        Assert.Equal(1, row.GetProperty("studentCount").GetInt32());
        Assert.Equal(0, row.GetProperty("submittedCount").GetInt32());
        Assert.Equal(0, row.GetProperty("ungradedCount").GetInt32());

        var classes = await GetJsonAsync(director, "/api/Classes");
        var cls = classes.GetProperty("data").EnumerateArray().First(c => c.GetProperty("id").GetInt32() == classId);
        Assert.Equal(0, cls.GetProperty("waitlistCount").GetInt32());
        Assert.True(cls.TryGetProperty("nextSessionAtUtc", out _));
        Assert.True(cls.TryGetProperty("pendingPaymentCount", out _));

        var termId = (await GetJsonAsync(director, "/api/Terms")).GetProperty("data")[0].GetProperty("id").GetInt32();
        var revenue = await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}");
        var r = revenue.GetProperty("data");
        Assert.True(r.TryGetProperty("invoicedTotal", out _));
        Assert.True(r.TryGetProperty("outstandingTotal", out _));
        Assert.Equal(JsonValueKind.Array, r.GetProperty("byCourse").ValueKind);
    }

    [Fact]
    public async Task Recent_placement_attempts_are_staff_only()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var studentId = await CreateStudentAsync(director);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        var recent = await GetJsonAsync(director, "/api/Placement/attempts/recent?take=5");
        Assert.Equal(JsonValueKind.Array, recent.GetProperty("data").ValueKind);

        var denied = await RawAsync(student, HttpMethod.Get, "/api/Placement/attempts/recent", null);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Closing_a_session_broadcasts_session_ended()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        await using var studentHub = BuildHub(student);
        var ended = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("SessionEnded", p => ended.TrySetResult(JsonSerializer.SerializeToElement(p)));
        await studentHub.StartAsync();
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", new { });
        var payload = await ended.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(sessionId, payload.GetProperty("sessionId").GetInt32());
    }

    // ─── helpers ───────────────────────────────────────────────────────────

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

    private async Task EnrollAsync(string token, int classId, int studentUserId)
        => await SendAsync(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });

    private async Task<int> EnrollAndGetIdAsync(string token, int classId, int studentUserId)
        => (await SendAsync(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId }))
            .GetProperty("data").GetProperty("id").GetInt32();

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"rm{Guid.NewGuid():N}"[..12] + "@institute.local";
        var json = await SendAsync(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Management",
    lastName = "Student",
    password = StudentPw,
    role = "Student",
    phone = "09120000000",
    phoneCountryCode = "IR"
});
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> StudentEmailAsync(string directorToken, int userId)
        => (await GetJsonAsync(directorToken, $"/api/Users/{userId}")).GetProperty("data").GetProperty("email").GetString()!;

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        var json = await SendAsync(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"RM {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        });
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> FindUserIdAsync(string token, string role)
        => (await GetJsonAsync(token, $"/api/Users?role={role}")).GetProperty("data")[0].GetProperty("id").GetInt32();

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetJsonAsync(string token, string url)
    {
        var res = await RawAsync(token, HttpMethod.Get, url, null);
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{url} → {(int)res.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private async Task<JsonElement> SendAsync(string token, HttpMethod method, string url, object? body)
    {
        var res = await RawAsync(token, method, url, body);
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{method} {url} → {(int)res.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private async Task<HttpResponseMessage> RawAsync(string token, HttpMethod method, string url, object? body)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }
}
