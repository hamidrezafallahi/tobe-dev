using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class DebtorTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public DebtorTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P058_Overdue_list_excludes_paid_and_future_due()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var overdueId = await IssueInvoiceAsync(director, 300_000, "Debtor Overdue");
        var futureId = await IssueInvoiceAsync(director, 200_000, "Debtor Future");
        var paidId = await IssueInvoiceAsync(director, 100_000, "Debtor Paid");

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{paidId}/payments", new
        {
            amount = 100_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        await SetDueDateAsync(overdueId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        await SetDueDateAsync(paidId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));

        var overdue = await GetJsonAsync(director, "/api/Invoices?status=Overdue");
        var overdueIds = overdue.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32())
            .ToHashSet();
        Assert.Contains(overdueId, overdueIds);
        Assert.DoesNotContain(futureId, overdueIds);
        Assert.DoesNotContain(paidId, overdueIds);

        var unpaid = await GetJsonAsync(director, "/api/Invoices?unpaid=true");
        var unpaidIds = unpaid.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32())
            .ToHashSet();
        Assert.Contains(overdueId, unpaidIds);
        Assert.Contains(futureId, unpaidIds);
        Assert.DoesNotContain(paidId, unpaidIds);
    }

    [Fact]
    public async Task P058_Search_filters_overdue_by_student_name()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var matchId = await IssueInvoiceAsync(director, 150_000, "Nima DebtorUnique");
        var otherId = await IssueInvoiceAsync(director, 150_000, "Other Debtor");
        await SetDueDateAsync(matchId, yesterday);
        await SetDueDateAsync(otherId, yesterday);

        var found = await GetJsonAsync(director, "/api/Invoices?status=Overdue&q=DebtorUnique");
        var ids = found.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32())
            .ToList();
        Assert.Contains(matchId, ids);
        Assert.DoesNotContain(otherId, ids);
    }

    [Fact]
    public async Task P058_Teacher_cannot_list_debtors()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/Invoices?status=Overdue");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req)).StatusCode);
    }

    private async Task SetDueDateAsync(int invoiceId, DateOnly due)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.FirstAsync(i => i.Id == invoiceId);
        db.Entry(invoice).Property(x => x.DueDate).CurrentValue = due;
        await db.SaveChangesAsync();
    }

    private async Task<int> IssueInvoiceAsync(string token, decimal amount, string studentName)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var classId = await CreateClassAsync(token, teacherId);
        var student = await CreateStudentAsync(token, studentName);
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student
        });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Debtor fee",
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

    private async Task<int> CreateStudentAsync(string token, string fullName)
    {
        var email = $"dbt{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName,
            password = "Student#12345",
            role = "Student"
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
            title = $"Db {Guid.NewGuid():N}"[..14],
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
