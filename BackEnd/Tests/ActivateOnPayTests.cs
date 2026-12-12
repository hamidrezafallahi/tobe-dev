using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class ActivateOnPayApiFactory : InstituteApiFactory
{
    protected override IReadOnlyDictionary<string, string?> ExtraConfig =>
        new Dictionary<string, string?> { ["Billing:ActivateOnPay"] = "true" };
}

public class ActivateOnPayTests : IClassFixture<ActivateOnPayApiFactory>
{
    private readonly HttpClient _client;

    public ActivateOnPayTests(ActivateOnPayApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P057_Enroll_stays_pending_until_invoice_is_paid()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var policy = await GetJsonAsync(director, "/api/Invoices/billing-policy");
        Assert.True(policy.GetProperty("data").GetProperty("activateOnPay").GetBoolean());

        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student
        });
        var enrollRes = await _client.SendAsync(enroll);
        enrollRes.EnsureSuccessStatusCode();
        var enrollment = JsonDocument.Parse(await enrollRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("PendingPayment", enrollment.GetProperty("status").GetString());
        var enrollmentId = enrollment.GetProperty("id").GetInt32();

        await PutClassFeeAsync(director, classId, 400_000);
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var invoiceId = JsonDocument.Parse(await (await _client.SendAsync(issue)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var partial = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 100_000,
            method = "Cash"
        });
        (await _client.SendAsync(partial)).EnsureSuccessStatusCode();
        Assert.Equal("PendingPayment", await EnrollmentStatusAsync(director, classId, enrollmentId));

        using var rest = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 300_000,
            method = "Card"
        });
        (await _client.SendAsync(rest)).EnsureSuccessStatusCode();
        Assert.Equal("Active", await EnrollmentStatusAsync(director, classId, enrollmentId));

        var audit = await GetJsonAsync(director, $"/api/Classes/enrollments/{enrollmentId}/audit");
        Assert.Contains(
            audit.GetProperty("data").EnumerateArray(),
            row => row.GetProperty("toStatus").GetString() == "Active"
                   && (row.GetProperty("note").GetString() ?? "").Contains("invoice paid"));
    }

    [Fact]
    public async Task P057_Paid_does_not_activate_when_class_is_full()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, capacity: 1);
        await PutClassFeeAsync(director, classId, 50_000);

        var first = await CreateStudentAsync(director);
        var second = await CreateStudentAsync(director);
        var firstEnrollmentId = await EnrollAsync(director, classId, first);
        var secondEnrollmentId = await EnrollAsync(director, classId, second);

        using var activate = AuthedJson(director, HttpMethod.Post,
            $"/api/Classes/enrollments/{firstEnrollmentId}/activate", new { note = "seat" });
        (await _client.SendAsync(activate)).EnsureSuccessStatusCode();

        var secondInvoiceId = await IssueInvoiceAsync(director, secondEnrollmentId);
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{secondInvoiceId}/payments", new
        {
            amount = 50_000,
            method = "Transfer"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();
        Assert.Equal("PendingPayment", await EnrollmentStatusAsync(director, classId, secondEnrollmentId));
    }

    private async Task<int> EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        var res = await _client.SendAsync(enroll);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> IssueInvoiceAsync(string token, int enrollmentId)
    {
        using var issue = AuthedJson(token, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task PutClassFeeAsync(string token, int classId, decimal amount)
    {
        using var req = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Activate fee",
            amount
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task<string> EnrollmentStatusAsync(string token, int classId, int enrollmentId)
    {
        var list = await GetJsonAsync(token, $"/api/Classes/{classId}/enrollments");
        return list.GetProperty("data").EnumerateArray()
            .First(e => e.GetProperty("id").GetInt32() == enrollmentId)
            .GetProperty("status").GetString()!;
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int capacity = 10)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Aop {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"aop{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "Activate Student",
            password = "Student#12345",
            role = "Student"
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

public class ActivateOnPayOffTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public ActivateOnPayOffTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P057_Payment_does_not_auto_activate_when_flag_is_off()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var policy = await GetJsonAsync(director, "/api/Invoices/billing-policy");
        Assert.False(policy.GetProperty("data").GetProperty("activateOnPay").GetBoolean());

        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);
        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new
        {
            studentUserId = student,
            asPendingPayment = true
        });
        var enrollmentId = JsonDocument.Parse(await (await _client.SendAsync(enroll)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var fee = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Off fee",
            amount = 80_000
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var invoiceId = JsonDocument.Parse(await (await _client.SendAsync(issue)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 80_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var status = list.GetProperty("data").EnumerateArray()
            .First(e => e.GetProperty("id").GetInt32() == enrollmentId)
            .GetProperty("status").GetString();
        Assert.Equal("PendingPayment", status);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Off {Guid.NewGuid():N}"[..14],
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

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"off{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "Off Student",
            password = "Student#12345",
            role = "Student"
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
