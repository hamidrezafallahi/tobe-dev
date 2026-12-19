using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P085 — AuditLog writes for enroll/pay/role/grade/kick + Director search.</summary>
public class AuditLogTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public AuditLogTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Search_pages_filtered_logs_newest_first_without_repeating_rows()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var action = $"Paging-{Guid.NewGuid():N}";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.AddRange(Enumerable.Range(1, 5)
                .Select(id => LanguageInstitute.Domain.Entities.AuditLog.Create(action, "User", id, null)));
            await db.SaveChangesAsync();
        }

        var collected = new List<int>();
        for (var page = 1; page <= 3; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/AuditLogs?action={action}&page={page}&take=2");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
            using var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var data = json.RootElement.GetProperty("data");
            Assert.Equal(5, data.GetProperty("totalCount").GetInt32());
            Assert.Equal(page, data.GetProperty("pageNumber").GetInt32());
            collected.AddRange(data.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("entityId").GetInt32()));
        }

        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, collected);
    }

    [Fact]
    public async Task P085_Enroll_pay_role_grade_kick_are_searchable_by_director()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);

        // Enrollment
        using (var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll",
                   new { studentUserId = student.Id }))
        {
            (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        }

        // Payment
        var invoiceId = await IssueInvoiceAsync(director, classId, student.Id, 120_000);
        using (var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
               {
                   amount = 120_000,
                   method = "Cash",
                   referenceCode = "AUD-P085"
               }))
        {
            (await _client.SendAsync(pay)).EnsureSuccessStatusCode();
        }

        // Role change (Student → Teacher then back is not needed; create dedicated user)
        var roleUser = await CreateStudentAsync(director, "Role audit");
        using (var upd = AuthedJson(director, HttpMethod.Put, $"/api/Users/{roleUser.Id}", new
{
    firstName = (roleUser.FullName).Split(' ', 2)[0],
    lastName = (roleUser.FullName).Contains(' ') ? (roleUser.FullName)[((roleUser.FullName).IndexOf(' ') + 1)..] : "Fixture",
    phone = (string? )null,
    role = "Teacher",
    isActive = true,
    newPassword = (string? )null,
    phoneCountryCode = "IR"
}))
        {
            (await _client.SendAsync(upd)).EnsureSuccessStatusCode();
        }

        // Grade
        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var assignmentId = await CreateAssignmentAsync(teacher, classId);
        int submissionId;
        using (var submit = AuthedJson(studentToken, HttpMethod.Post,
                   $"/api/Assignments/{assignmentId}/submission/submit",
                   new { bodyText = "Audit grade essay" }))
        {
            var submitRes = await _client.SendAsync(submit);
            submitRes.EnsureSuccessStatusCode();
            submissionId = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        }

        using (var grade = AuthedJson(teacher, HttpMethod.Post,
                   $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade",
                   new { score = 9, feedback = "Audit ok" }))
        {
            (await _client.SendAsync(grade)).EnsureSuccessStatusCode();
        }

        // Kick
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(studentToken);
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);
        await teacherHub.InvokeAsync("Kick", student.Id);
        await teacherHub.InvokeAsync("LeaveRoom");

        var enrollHits = await SearchAsync(director, action: "EnrollmentCreated");
        Assert.Contains(enrollHits, x =>
            x.GetProperty("action").GetString() == "EnrollmentCreated"
            && x.GetProperty("entityType").GetString() == "ClassEnrollment");

        var payHits = await SearchAsync(director, action: "PaymentRecorded", q: "AUD-P085");
        Assert.Contains(payHits, x =>
            x.GetProperty("action").GetString() == "PaymentRecorded"
            && x.GetProperty("entityType").GetString() == "Invoice"
            && x.GetProperty("entityId").GetInt32() == invoiceId);

        var roleHits = await SearchAsync(director, action: "RoleChanged", entityId: roleUser.Id);
        Assert.Contains(roleHits, x =>
            x.GetProperty("action").GetString() == "RoleChanged"
            && x.GetProperty("entityType").GetString() == "User"
            && x.GetProperty("entityId").GetInt32() == roleUser.Id
            && (x.GetProperty("afterJson").GetString() ?? "").Contains("Teacher", StringComparison.Ordinal));

        var gradeHits = await SearchAsync(director, action: "GradeChanged", entityId: submissionId);
        Assert.Contains(gradeHits, x =>
            x.GetProperty("action").GetString() == "GradeChanged"
            && x.GetProperty("entityType").GetString() == "AssignmentSubmission");

        var kickHits = await SearchAsync(director, action: "SessionKick", entityId: sessionId);
        Assert.Contains(kickHits, x =>
            x.GetProperty("action").GetString() == "SessionKick"
            && x.GetProperty("entityType").GetString() == "LiveSession"
            && x.GetProperty("entityId").GetInt32() == sessionId);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "EnrollmentCreated"));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "PaymentRecorded"));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "RoleChanged"));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "GradeChanged"));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "SessionKick"));
    }

    [Fact]
    public async Task P085_Teacher_cannot_search_audit_logs()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/AuditLogs");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    private async Task<List<JsonElement>> SearchAsync(
        string token,
        string? action = null,
        string? q = null,
        int? entityId = null)
    {
        var qs = new List<string> { "take=100" };
        if (!string.IsNullOrWhiteSpace(action)) qs.Add($"action={Uri.EscapeDataString(action)}");
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q)}");
        if (entityId is > 0) qs.Add($"entityId={entityId}");
        var json = await GetJsonAsync(token, $"/api/AuditLogs?{string.Join('&', qs)}");
        return json.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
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

    private async Task<int> IssueInvoiceAsync(string token, int classId, int studentUserId, decimal amount)
    {
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Audit fee",
            amount
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var enrollments = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")
            .EnumerateArray()
            .First(e => e.GetProperty("studentUserId").GetInt32() == studentUserId)
            .GetProperty("id").GetInt32();
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateAssignmentAsync(string token, int classId)
    {
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Assignments", new
        {
            classId,
            title = "P085 work",
            instructions = "Submit.",
            dueAtUtc = DateTime.UtcNow.AddDays(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = true,
            moduleId = (int?)null
        });
        var res = await _client.SendAsync(create);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<(int Id, string Email, string FullName)> CreateStudentAsync(
        string token,
        string? fullName = null)
    {
        var email = $"aud{Guid.NewGuid():N}"[..12] + "@institute.local";
        var name = fullName ?? "Audit Student";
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
        return (id, email, name);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Aud {Guid.NewGuid():N}"[..14],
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
