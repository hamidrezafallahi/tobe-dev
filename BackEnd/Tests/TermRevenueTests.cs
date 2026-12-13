using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class TermRevenueTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public TermRevenueTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P063_Director_sees_paid_total_in_term_range()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var (termId, invoiceId) = await IssueInvoiceOnTermAsync(director, 400_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 400_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var report = await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}");
        var data = report.GetProperty("data");
        Assert.Equal(termId, data.GetProperty("termId").GetInt32());
        Assert.Equal(400_000, data.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(1, data.GetProperty("paymentCount").GetInt32());
        Assert.Equal(0, data.GetProperty("creditNoteTotal").GetDecimal());
        Assert.Equal(400_000, data.GetProperty("netTotal").GetDecimal());
        var method = Assert.Single(data.GetProperty("byMethod").EnumerateArray());
        Assert.Equal("Cash", method.GetProperty("method").GetString());
        Assert.Equal(400_000, method.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task P063_Credit_notes_reduce_net_in_range()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var (termId, invoiceId) = await IssueInvoiceOnTermAsync(director, 300_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 120_000,
            method = "Transfer"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        using var voidReq = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/void", new
        {
            reason = "Refund term revenue"
        });
        (await _client.SendAsync(voidReq)).EnsureSuccessStatusCode();

        var report = await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}");
        var data = report.GetProperty("data");
        Assert.Equal(120_000, data.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(120_000, data.GetProperty("creditNoteTotal").GetDecimal());
        Assert.Equal(0, data.GetProperty("netTotal").GetDecimal());
        Assert.Equal(1, data.GetProperty("creditNoteCount").GetInt32());
    }

    [Fact]
    public async Task P063_Date_filter_excludes_outside_range()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var (termId, invoiceId) = await IssueInvoiceOnTermAsync(director, 50_000);
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 50_000,
            method = "Card"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var farPast = "2000-01-01";
        var farPastEnd = "2000-01-31";
        var empty = await GetJsonAsync(
            director,
            $"/api/Invoices/revenue?termId={termId}&from={farPast}&to={farPastEnd}");
        Assert.Equal(0, empty.GetProperty("data").GetProperty("paidTotal").GetDecimal());
        Assert.Equal(0, empty.GetProperty("data").GetProperty("paymentCount").GetInt32());
    }

    [Fact]
    public async Task P063_Staff_and_teacher_forbidden()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var (termId, _) = await IssueInvoiceOnTermAsync(director, 10_000);

        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Invoices/revenue?termId={termId}");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staff);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(staffReq)).StatusCode);

        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var teacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Invoices/revenue?termId={termId}");
        teacherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherReq)).StatusCode);
    }

    private async Task<(int TermId, int InvoiceId)> IssueInvoiceOnTermAsync(string token, decimal amount)
    {
        var termId = await CreateTermAsync(token);
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var classId = await CreateClassAsync(token, teacherId, termId);
        var student = await CreateStudentAsync(token);
        await EnrollAsync(token, classId, student);
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Rev fee",
            amount
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var enrollments = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        var invoiceId = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (termId, invoiceId);
    }

    private async Task<int> CreateTermAsync(string token)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3));
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = $"Revenue {suffix}",
            code = $"RV{suffix}"[..10],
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"rev{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "Rev Student",
            password = "Student#12345",
            role = "Student"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int termId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Rev {Guid.NewGuid():N}"[..14],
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
