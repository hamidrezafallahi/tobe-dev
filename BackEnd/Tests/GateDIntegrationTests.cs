using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P068 Gate D — one pilot term with full manual collection (FeePlan → Invoice → Debt → Pay → Receipt).</summary>
public class GateDIntegrationTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;
    private readonly InstituteApiFactory _factory;

    public GateDIntegrationTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P068_Pilot_term_manual_collection_end_to_end()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var termId = await CreateTermAsync(director);
        var student = await CreateStudentAsync(director);
        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var classId = await CreateClassAsync(director, teacherId, termId);
        await EnrollAsync(director, classId, student.Id);

        // FeePlan
        const decimal fee = 500_000m;
        using var feeReq = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Gate D tuition",
            amount = fee
        });
        (await _client.SendAsync(feeReq)).EnsureSuccessStatusCode();
        var plans = await GetJsonAsync(director, $"/api/FeePlans?classId={classId}");
        Assert.Contains(plans.GetProperty("data").EnumerateArray(), p =>
            p.GetProperty("amount").GetDecimal() == fee);

        // Invoice
        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var issueRes = await _client.SendAsync(issue);
        issueRes.EnsureSuccessStatusCode();
        var invoice = JsonDocument.Parse(await issueRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        var invoiceId = invoice.GetProperty("id").GetInt32();
        Assert.Equal("Issued", invoice.GetProperty("status").GetString());
        Assert.Equal(fee, invoice.GetProperty("netAmount").GetDecimal());

        // Debt report — past due → Overdue
        await SetDueDateAsync(invoiceId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        var overdue = await GetJsonAsync(director, "/api/Invoices?status=Overdue");
        Assert.Contains(overdue.GetProperty("data").EnumerateArray(), i =>
            i.GetProperty("id").GetInt32() == invoiceId);

        // Partial then full cash payment
        using var partial = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 200_000,
            method = "Cash",
            referenceCode = "GD-PART"
        });
        var partialRes = await _client.SendAsync(partial);
        partialRes.EnsureSuccessStatusCode();
        Assert.Equal("Overdue", JsonDocument.Parse(await partialRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("status").GetString());

        using var remainder = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 300_000,
            method = "Transfer",
            referenceCode = "GD-FULL"
        });
        var paidRes = await _client.SendAsync(remainder);
        paidRes.EnsureSuccessStatusCode();
        var paidInvoice = JsonDocument.Parse(await paidRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data");
        Assert.Equal("Paid", paidInvoice.GetProperty("status").GetString());
        Assert.Equal(0, paidInvoice.GetProperty("remainingAmount").GetDecimal());
        var payments = paidInvoice.GetProperty("payments").EnumerateArray().ToList();
        Assert.Equal(2, payments.Count);
        var paymentId = payments[0].GetProperty("id").GetInt32();

        // Debt report cleared for this invoice
        var overdueAfter = await GetJsonAsync(director, "/api/Invoices?status=Overdue");
        Assert.DoesNotContain(overdueAfter.GetProperty("data").EnumerateArray(), i =>
            i.GetProperty("id").GetInt32() == invoiceId);

        // Receipt PDF
        using var receiptReq = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Invoices/{invoiceId}/payments/{paymentId}/receipt.pdf");
        receiptReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var receiptRes = await _client.SendAsync(receiptReq);
        receiptRes.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", receiptRes.Content.Headers.ContentType?.MediaType);
        var receiptBytes = await receiptRes.Content.ReadAsByteArrayAsync();
        Assert.True(receiptBytes.Length > 200);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(receiptBytes, 0, 4));

        // Director term revenue (pilot closure)
        var revenue = await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}");
        var rev = revenue.GetProperty("data");
        Assert.Equal(termId, rev.GetProperty("termId").GetInt32());
        Assert.Equal(fee, rev.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(fee, rev.GetProperty("netTotal").GetDecimal());
        Assert.Equal(2, rev.GetProperty("paymentCount").GetInt32());

        // Student sees own paid invoice
        var mine = await GetJsonAsync(studentToken, "/api/Invoices/mine");
        var myRow = Assert.Single(
            mine.GetProperty("data").EnumerateArray(),
            i => i.GetProperty("id").GetInt32() == invoiceId);
        Assert.Equal("Paid", myRow.GetProperty("status").GetString());
    }

    private async Task SetDueDateAsync(int invoiceId, DateOnly due)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.FirstAsync(i => i.Id == invoiceId);
        db.Entry(invoice).Property(x => x.DueDate).CurrentValue = due;
        await db.SaveChangesAsync();
    }

    private async Task<int> CreateTermAsync(string token)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3));
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = $"Gate D {suffix}",
            code = $"GD{suffix}"[..10],
            startDate = start.ToString("yyyy-MM-dd"),
            endDate = end.ToString("yyyy-MM-dd")
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"gd{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Gate",
    lastName = "D Student",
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int termId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"GateD {Guid.NewGuid():N}"[..14],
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
