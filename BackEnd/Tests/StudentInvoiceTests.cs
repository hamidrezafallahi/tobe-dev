using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class StudentInvoiceTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public StudentInvoiceTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P065_Student_sees_own_invoices_and_payment_status()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director, "Own Student");
        var other = await CreateStudentAsync(director, "Other Student");
        var ownInvoiceId = await IssueInvoiceForStudentAsync(director, student.Id, 180_000);
        var otherInvoiceId = await IssueInvoiceForStudentAsync(director, other.Id, 90_000);

        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{ownInvoiceId}/payments", new
        {
            amount = 80_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var studentToken = await LoginAsync(student.Email, "Student#12345");
        var mine = await GetJsonAsync(studentToken, "/api/Invoices/mine");
        var rows = mine.GetProperty("data").EnumerateArray().ToList();
        Assert.Single(rows);
        Assert.Equal(ownInvoiceId, rows[0].GetProperty("id").GetInt32());
        Assert.Equal("PartiallyPaid", rows[0].GetProperty("status").GetString());
        Assert.Equal(80_000, rows[0].GetProperty("paidAmount").GetDecimal());
        Assert.Equal(100_000, rows[0].GetProperty("remainingAmount").GetDecimal());
        Assert.DoesNotContain(rows, r => r.GetProperty("id").GetInt32() == otherInvoiceId);
    }

    [Fact]
    public async Task P065_Teacher_and_staff_cannot_use_mine()
    {
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var teacherReq = new HttpRequestMessage(HttpMethod.Get, "/api/Invoices/mine");
        teacherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherReq)).StatusCode);

        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/Invoices/mine");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", staff);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(staffReq)).StatusCode);
    }

    [Fact]
    public async Task P065_Student_cannot_list_all_or_record_payment()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director, "Readonly Student");
        var invoiceId = await IssueInvoiceForStudentAsync(director, student.Id, 50_000);
        var studentToken = await LoginAsync(student.Email, "Student#12345");

        using var list = new HttpRequestMessage(HttpMethod.Get, "/api/Invoices");
        list.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(list)).StatusCode);

        using var pay = AuthedJson(studentToken, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 50_000,
            method = "Cash"
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(pay)).StatusCode);
    }

    private async Task<int> IssueInvoiceForStudentAsync(string token, int studentUserId, decimal amount)
    {
        var teacherId = await FindUserIdAsync(token, "Teacher");
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var cls = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"StuInv {Guid.NewGuid():N}"[..16],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(cls)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Student fee",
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

    private async Task<(int Id, string Email)> CreateStudentAsync(string token, string fullName)
    {
        var email = $"sinv{Guid.NewGuid():N}"[..12] + "@institute.local";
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
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (id, email);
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
