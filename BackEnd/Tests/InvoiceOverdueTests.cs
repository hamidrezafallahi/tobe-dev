using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceOverdueTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public InvoiceOverdueTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P056_Sweep_marks_past_due_issued_and_partial_overdue()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var pastDueId = await IssueInvoiceAsync(director, 800_000);
        var partialId = await IssueInvoiceAsync(director, 500_000);
        var futureId = await IssueInvoiceAsync(director, 200_000);
        var paidId = await IssueInvoiceAsync(director, 100_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{partialId}/payments", new
        {
            amount = 100_000,
            method = "Card"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        using var payFull = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{paidId}/payments", new
        {
            amount = 100_000,
            method = "Cash"
        });
        (await _client.SendAsync(payFull)).EnsureSuccessStatusCode();

        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        await SetDueDateAsync(pastDueId, yesterday);
        await SetDueDateAsync(partialId, yesterday);
        await SetDueDateAsync(paidId, yesterday);

        using var sweep = AuthedJson(director, HttpMethod.Post, "/api/Invoices/overdue-sweep", new { });
        var sweepRes = await _client.SendAsync(sweep);
        sweepRes.EnsureSuccessStatusCode();
        var marked = JsonDocument.Parse(await sweepRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("markedCount").GetInt32();
        Assert.True(marked >= 2);

        Assert.Equal("Overdue", await StatusOfAsync(director, pastDueId));
        Assert.Equal("Overdue", await StatusOfAsync(director, partialId));
        Assert.Equal("Issued", await StatusOfAsync(director, futureId));
        Assert.Equal("Paid", await StatusOfAsync(director, paidId));
    }

    [Fact]
    public async Task P056_Payment_clears_overdue_when_paid_in_full()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 300_000);
        await SetDueDateAsync(invoiceId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));

        using var sweep = AuthedJson(director, HttpMethod.Post, "/api/Invoices/overdue-sweep", new { });
        (await _client.SendAsync(sweep)).EnsureSuccessStatusCode();
        Assert.Equal("Overdue", await StatusOfAsync(director, invoiceId));

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 300_000,
            method = "Transfer",
            referenceCode = "OD-1"
        });
        var res = await _client.SendAsync(pay);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Paid", data.GetProperty("status").GetString());
    }

    [Fact]
    public async Task P056_Teacher_cannot_run_overdue_sweep()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var sweep = AuthedJson(teacher, HttpMethod.Post, "/api/Invoices/overdue-sweep", new { });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(sweep)).StatusCode);
    }

    private async Task SetDueDateAsync(int invoiceId, DateOnly due)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.FirstAsync(i => i.Id == invoiceId);
        db.Entry(invoice).Property(x => x.DueDate).CurrentValue = due;
        await db.SaveChangesAsync();
    }

    private async Task<string> StatusOfAsync(string token, int invoiceId)
    {
        var json = await GetJsonAsync(token, $"/api/Invoices/{invoiceId}");
        return json.GetProperty("data").GetProperty("status").GetString()!;
    }

    private async Task<int> IssueInvoiceAsync(string token, decimal amount)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var classId = await CreateClassAsync(token, teacherId);
        var student = await CreateStudentAsync(token);
        await EnrollAsync(token, classId, student);
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Overdue fee",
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

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"od{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Overdue",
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
            title = $"Od {Guid.NewGuid():N}"[..14],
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
