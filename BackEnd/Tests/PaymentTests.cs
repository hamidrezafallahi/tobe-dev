using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class PaymentTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public PaymentTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P055_Staff_records_cash_receipt_and_marks_paid()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 750_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 750_000,
            method = "Cash",
            referenceCode = "R-1"
        });
        var res = await _client.SendAsync(pay);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Paid", data.GetProperty("status").GetString());
        Assert.Equal(750_000, data.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(0, data.GetProperty("remainingAmount").GetDecimal());
        var payment = Assert.Single(data.GetProperty("payments").EnumerateArray());
        Assert.Equal(750_000, payment.GetProperty("amount").GetDecimal());
        Assert.Equal("Cash", payment.GetProperty("method").GetString());
        Assert.Equal("R-1", payment.GetProperty("referenceCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(payment.GetProperty("receivedByName").GetString()));
    }

    [Fact]
    public async Task P055_Partial_card_then_transfer_completes()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 1_000_000);

        using var first = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 400_000,
            method = "Card"
        });
        var firstRes = await _client.SendAsync(first);
        firstRes.EnsureSuccessStatusCode();
        var partial = JsonDocument.Parse(await firstRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("PartiallyPaid", partial.GetProperty("status").GetString());
        Assert.Equal(600_000, partial.GetProperty("remainingAmount").GetDecimal());

        using var second = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 600_000,
            method = "Transfer",
            referenceCode = "TRX-22"
        });
        var secondRes = await _client.SendAsync(second);
        secondRes.EnsureSuccessStatusCode();
        var paid = JsonDocument.Parse(await secondRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Paid", paid.GetProperty("status").GetString());
        Assert.Equal(2, paid.GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task P055_Overpay_and_gateway_are_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 100_000);

        using var over = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 100_001,
            method = "Cash"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(over)).StatusCode);

        using var gateway = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 10,
            method = "OnlineGateway"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(gateway)).StatusCode);
    }

    [Fact]
    public async Task P055_Teacher_cannot_record_payment()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 50_000);

        using var pay = AuthedJson(teacher, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 50_000,
            method = "Cash"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(pay)).StatusCode);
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
            title = "Pay fee",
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
        var email = $"pay{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Pay",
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
        {
            title = $"Pay {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10,
            courseId = (await GetJsonAsync(token, "/api/Courses")).GetProperty("data")[0].GetProperty("id").GetInt32(),
            plannedSessionCount = 12,
            sessionDurationMinutes = 90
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
