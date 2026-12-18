using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceDiscountTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public InvoiceDiscountTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P061_Staff_applies_discount_and_net_updates()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 1_000_000);

        using var disc = AuthedJson(director, HttpMethod.Put, $"/api/Invoices/{invoiceId}/discount", new
        {
            discountAmount = 150_000,
            reason = "Early bird"
        });
        var res = await _client.SendAsync(disc);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(150_000, data.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(850_000, data.GetProperty("netAmount").GetDecimal());
        Assert.Equal(850_000, data.GetProperty("remainingAmount").GetDecimal());
        var change = Assert.Single(data.GetProperty("discountChanges").EnumerateArray());
        Assert.Equal(0, change.GetProperty("fromAmount").GetDecimal());
        Assert.Equal(150_000, change.GetProperty("toAmount").GetDecimal());
        Assert.Equal("Early bird", change.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task P061_Discount_then_full_payment_uses_net()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 500_000);

        using var disc = AuthedJson(director, HttpMethod.Put, $"/api/Invoices/{invoiceId}/discount", new
        {
            discountAmount = 50_000,
            reason = "Promo"
        });
        (await _client.SendAsync(disc)).EnsureSuccessStatusCode();

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 450_000,
            method = "Cash"
        });
        var payRes = await _client.SendAsync(pay);
        payRes.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await payRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Paid", data.GetProperty("status").GetString());
        Assert.Equal(0, data.GetProperty("remainingAmount").GetDecimal());
    }

    [Fact]
    public async Task P061_Discount_exceeding_total_is_rejected()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 100_000);

        using var disc = AuthedJson(director, HttpMethod.Put, $"/api/Invoices/{invoiceId}/discount", new
        {
            discountAmount = 100_001
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(disc)).StatusCode);
    }

    [Fact]
    public async Task P061_Teacher_cannot_apply_discount()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 80_000);

        using var disc = AuthedJson(teacher, HttpMethod.Put, $"/api/Invoices/{invoiceId}/discount", new
        {
            discountAmount = 10_000,
            reason = "Nope"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(disc)).StatusCode);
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
            title = "Disc fee",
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
        var email = $"disc{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Disc",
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
            title = $"Disc {Guid.NewGuid():N}"[..14],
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
