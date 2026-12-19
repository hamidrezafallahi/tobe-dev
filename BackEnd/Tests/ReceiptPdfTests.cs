using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class ReceiptPdfTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ReceiptPdfTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P059_Staff_downloads_payment_receipt_pdf()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 250_000);
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 250_000,
            method = "Cash",
            referenceCode = "R-PDF"
        });
        var payRes = await _client.SendAsync(pay);
        payRes.EnsureSuccessStatusCode();
        var paymentId = JsonDocument.Parse(await payRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("payments")[0].GetProperty("id").GetInt32();

        using var req = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Invoices/{invoiceId}/payments/{paymentId}/receipt.pdf");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 200);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Contains("receipt-", res.Content.Headers.ContentDisposition?.FileNameStar
            ?? res.Content.Headers.ContentDisposition?.FileName ?? "");
    }

    [Fact]
    public async Task P059_Unknown_payment_is_not_found_and_teacher_is_forbidden()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 80_000);
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 80_000,
            method = "Card"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        using var missing = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Invoices/{invoiceId}/payments/999999/receipt.pdf");
        missing.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missing)).StatusCode);

        using var teacherGet = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/Invoices/{invoiceId}/payments/1/receipt.pdf");
        teacherGet.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherGet)).StatusCode);
    }

    private async Task<int> IssueInvoiceAsync(string token, decimal amount)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var classId = await CreateClassAsync(token, teacherId);
        var student = await CreateStudentAsync(token);
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student
        });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Receipt fee",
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"rcp{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Receipt",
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
            title = $"Rc {Guid.NewGuid():N}"[..14],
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
