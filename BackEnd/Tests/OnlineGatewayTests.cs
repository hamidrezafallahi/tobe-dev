using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class OnlineGatewayApiFactory : InstituteApiFactory
{
    protected override IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?> { ["Billing:OnlineGatewayEnabled"] = "true" };
}

public class OnlineGatewayTests : IClassFixture<OnlineGatewayApiFactory>
{
    private readonly HttpClient _client;

    public OnlineGatewayTests(OnlineGatewayApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P064_Sandbox_start_and_verify_marks_paid()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var policy = await GetJsonAsync(director, "/api/Invoices/billing-policy");
        Assert.True(policy.GetProperty("data").GetProperty("onlineGatewayEnabled").GetBoolean());

        var invoiceId = await IssueInvoiceAsync(director, 250_000, fromProgram: true);
        using var start = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/gateway/start", new { });
        var startRes = await _client.SendAsync(start);
        startRes.EnsureSuccessStatusCode();
        var startData = JsonDocument.Parse(await startRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var authority = startData.GetProperty("authority").GetString()!;
        Assert.StartsWith("SBX", authority);
        Assert.Equal(250_000, startData.GetProperty("amount").GetDecimal());
        Assert.Contains(authority, startData.GetProperty("paymentUrl").GetString());

        using var verify = AuthedJson(director, HttpMethod.Post, "/api/Invoices/gateway/verify", new
        {
            authority,
            success = true
        });
        var verifyRes = await _client.SendAsync(verify);
        verifyRes.EnsureSuccessStatusCode();
        var invoice = JsonDocument.Parse(await verifyRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Paid", invoice.GetProperty("status").GetString());
        Assert.Equal(0, invoice.GetProperty("remainingAmount").GetDecimal());
        var payment = Assert.Single(invoice.GetProperty("payments").EnumerateArray());
        Assert.Equal("OnlineGateway", payment.GetProperty("method").GetString());
        Assert.Equal(250_000, payment.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task P064_Sandbox_cancel_does_not_create_payment()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 80_000);
        using var start = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/gateway/start", new { });
        var startRes = await _client.SendAsync(start);
        startRes.EnsureSuccessStatusCode();
        var authority = JsonDocument.Parse(await startRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("authority").GetString()!;

        using var verify = AuthedJson(director, HttpMethod.Post, "/api/Invoices/gateway/verify", new
        {
            authority,
            success = false
        });
        (await _client.SendAsync(verify)).EnsureSuccessStatusCode();

        var invoice = await GetJsonAsync(director, $"/api/Invoices/{invoiceId}");
        Assert.Equal("Issued", invoice.GetProperty("data").GetProperty("status").GetString());
        Assert.Equal(0, invoice.GetProperty("data").GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task P064_Teacher_cannot_start_gateway()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var invoiceId = await IssueInvoiceAsync(director, 40_000);

        using var start = AuthedJson(teacher, HttpMethod.Post, $"/api/Invoices/{invoiceId}/gateway/start", new { });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(start)).StatusCode);
    }

    private async Task<int> IssueInvoiceAsync(string token, decimal amount, bool fromProgram = false)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        int? catalogCourseId = null;
        if (fromProgram)
        {
            var code = $"PG{Guid.NewGuid():N}"[..12];
            using var program = AuthedJson(token, HttpMethod.Post, "/api/Courses", new { name = code, code });
            var created = await _client.SendAsync(program);
            created.EnsureSuccessStatusCode();
            catalogCourseId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        }
        var classId = await CreateClassAsync(token, teacherId, catalogCourseId);
        var student = await CreateStudentAsync(token);
        await EnrollAsync(token, classId, student);
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId = fromProgram ? (int?)null : classId,
            courseId = catalogCourseId ?? await TestCatalog.SeedCourseIdAsync(_client, token),
            title = "Gw fee",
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
        var email = $"gw{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Gw",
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int? catalogCourseId = null)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Gw {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            courseId = catalogCourseId,
            plannedSessionCount = 24,
            sessionDurationMinutes = 90,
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

public class OnlineGatewayOffTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public OnlineGatewayOffTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P064_Gateway_disabled_by_default()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var policy = await GetJsonAsync(director, "/api/Invoices/billing-policy");
        Assert.False(policy.GetProperty("data").GetProperty("onlineGatewayEnabled").GetBoolean());

        var invoiceId = await IssueInvoiceAsync(director, 10_000);
        using var start = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/gateway/start", new { });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(start)).StatusCode);
    }

    private async Task<int> IssueInvoiceAsync(string token, decimal amount)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var cls = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Off {Guid.NewGuid():N}"[..14],
            level = "A2",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(cls)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var email = $"off{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var user = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Off",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var studentId = JsonDocument.Parse(await (await _client.SendAsync(user)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new { classId, title = "Off fee", amount });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var enrollments = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        return JsonDocument.Parse(await (await _client.SendAsync(issue)).Content.ReadAsStringAsync())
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
