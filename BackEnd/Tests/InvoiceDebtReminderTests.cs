using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceDebtReminderTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public InvoiceDebtReminderTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _factory.EmailSender.Clear();
    }

    [Fact]
    public async Task P066_Debt_due_soon_creates_in_app_and_email_once()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director);
        var invoiceId = await IssueInvoiceAsync(director, student.Id, 220_000);
        await SetDueDateAsync(invoiceId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2));

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var items = mine.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, n =>
            n.GetProperty("templateKey").GetString() == "invoice.debtReminder"
            && n.GetProperty("title").GetString() == "یادآوری بدهی"
            && n.GetProperty("body").GetString()!.Contains("220000"));

        Assert.Contains(_factory.EmailSender.Sent, m =>
            m.ToEmail == student.Email.ToLowerInvariant()
            && m.Subject.Contains("یادآوری بدهی"));
        var firstCount = _factory.EmailSender.Sent.Count(m =>
            m.ToEmail == student.Email.ToLowerInvariant() && m.Subject.Contains("یادآوری بدهی"));

        (await GetJsonAsync(studentToken, "/api/Notifications/mine")).GetProperty("isSuccess");
        var secondCount = _factory.EmailSender.Sent.Count(m =>
            m.ToEmail == student.Email.ToLowerInvariant() && m.Subject.Contains("یادآوری بدهی"));
        Assert.Equal(firstCount, secondCount);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logs = await db.EmailNotificationLogs
            .Where(l => l.UserId == student.Id && l.TemplateKey == "invoice.debtReminder")
            .ToListAsync();
        Assert.Single(logs);
    }

    [Fact]
    public async Task P066_Far_due_or_paid_is_not_notified()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director);
        var farId = await IssueInvoiceAsync(director, student.Id, 50_000);
        await SetDueDateAsync(farId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20));

        var paidId = await IssueInvoiceAsync(director, student.Id, 40_000);
        await SetDueDateAsync(paidId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{paidId}/payments", new
        {
            amount = 40_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Notifications/mine");
        var keys = mine.GetProperty("data").GetProperty("items").EnumerateArray()
            .Select(n => n.GetProperty("templateKey").GetString())
            .ToList();
        Assert.DoesNotContain("invoice.debtReminder", keys);
    }

    private async Task SetDueDateAsync(int invoiceId, DateOnly dueDate)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.FirstAsync(i => i.Id == invoiceId);
        db.Entry(invoice).Property(x => x.DueDate).CurrentValue = dueDate;
        await db.SaveChangesAsync();
    }

    private async Task<int> IssueInvoiceAsync(string token, int studentUserId, decimal amount)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var cls = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Debt {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(cls)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Debt fee",
            amount
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var enrollments = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"debt{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Debt",
    lastName = "Student",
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

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
