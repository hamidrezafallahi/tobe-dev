using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceVoidTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public InvoiceVoidTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P062_Staff_voids_unpaid_invoice_without_credit_note()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 200_000);

        using var voidReq = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/void", new
        {
            reason = "Duplicate issue"
        });
        var res = await _client.SendAsync(voidReq);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Void", data.GetProperty("status").GetString());
        Assert.Equal(0, data.GetProperty("creditNotes").GetArrayLength());
        var change = Assert.Single(data.GetProperty("voidChanges").EnumerateArray());
        Assert.Equal("Issued", change.GetProperty("fromStatus").GetString());
        Assert.Equal("Duplicate issue", change.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, change.GetProperty("creditNoteId").ValueKind);

        // Re-issue allowed after void
        var enrollments = await GetJsonAsync(director, $"/api/Invoices/{invoiceId}");
        var enrollmentId = enrollments.GetProperty("data").GetProperty("enrollmentId").GetInt32();
        using var reissue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        (await _client.SendAsync(reissue)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task P062_Void_with_payment_keeps_payments_and_adds_credit_note()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 500_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 200_000,
            method = "Cash",
            referenceCode = "KEEP"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        using var voidReq = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/void", new
        {
            reason = "Withdrawn"
        });
        var res = await _client.SendAsync(voidReq);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Void", data.GetProperty("status").GetString());
        Assert.Equal(1, data.GetProperty("payments").GetArrayLength());
        Assert.Equal(200_000, data.GetProperty("payments")[0].GetProperty("amount").GetDecimal());
        var note = Assert.Single(data.GetProperty("creditNotes").EnumerateArray());
        Assert.Equal(200_000, note.GetProperty("amount").GetDecimal());
        Assert.Equal("Withdrawn", note.GetProperty("reason").GetString());
        var change = Assert.Single(data.GetProperty("voidChanges").EnumerateArray());
        Assert.Equal("PartiallyPaid", change.GetProperty("fromStatus").GetString());
        Assert.True(change.GetProperty("creditNoteId").GetInt32() > 0);
    }

    [Fact]
    public async Task P062_Void_without_reason_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 10_000);

        using var voidReq = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/void", new
        {
            reason = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(voidReq)).StatusCode);
    }

    [Fact]
    public async Task P062_Teacher_cannot_void()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 15_000);

        using var voidReq = AuthedJson(teacher, HttpMethod.Post, $"/api/Invoices/{invoiceId}/void", new
        {
            reason = "Nope"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(voidReq)).StatusCode);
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
            title = "Void fee",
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
        var email = $"void{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Void",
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
            title = $"Void {Guid.NewGuid():N}"[..14],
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
