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

    [Fact]
    public async Task Course_revenue_groups_all_class_invoices_without_losing_totals()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var termId = await CreateTermAsync(director);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var code = $"RV{Guid.NewGuid():N}"[..12];
        async Task<JsonElement> Send(HttpMethod method, string url, object body)
        {
            using var req = AuthedJson(director, method, url, body);
            var response = await _client.SendAsync(req);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        }

        var catalogCourseId = (await Send(HttpMethod.Post, "/api/Courses", new { name = code, code })).GetProperty("id").GetInt32();
        var directId = (await Send(HttpMethod.Post, "/api/Classes", new
        {
            title = "Direct " + code, level = "A2", termId, courseId = catalogCourseId, teacherUserId = teacherId, capacity = 8,
            plannedSessionCount = 24, sessionDurationMinutes = 90
        })).GetProperty("id").GetInt32();
        var courseId = (await Send(HttpMethod.Post, "/api/Courses", new
        { code = "SECOND" + code, name = "Second " + code})).GetProperty("id").GetInt32();
        var legacyId = (await Send(HttpMethod.Post, "/api/Classes", new { courseId = courseId, title = "Fixture class", level = "B1", capacity = 8, plannedSessionCount = 12, sessionDurationMinutes = 60,  termId, teacherUserId = teacherId })).GetProperty("id").GetInt32();
        var unassigned = await CreateClassAsync(director, teacherId, termId);
        await Send(HttpMethod.Put, "/api/FeePlans", new { courseId = catalogCourseId, title = "Program fee", amount = 1000000m });
        await Send(HttpMethod.Put, "/api/FeePlans", new { courseId, title = "Legacy fee", amount = 700000m });
        await Send(HttpMethod.Put, "/api/FeePlans", new { classId = unassigned, title = "Unassigned fee", amount = 300000m });
        async Task<int> Issue(int classId)
        {
            var enrollment = await Send(HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = await CreateStudentAsync(director) });
            return (await Send(HttpMethod.Post, "/api/Invoices", new { enrollmentId = enrollment.GetProperty("id").GetInt32() })).GetProperty("id").GetInt32();
        }
        var directInvoice = await Issue(directId);
        var legacyInvoice = await Issue(legacyId);
        await Issue(unassigned);
        await Send(HttpMethod.Put, $"/api/Invoices/{directInvoice}/discount", new { discountAmount = 100000m, reason = "Discount" });
        await Send(HttpMethod.Post, $"/api/Invoices/{directInvoice}/payments", new { amount = 400000m, method = "Cash" });
        await Send(HttpMethod.Post, $"/api/Invoices/{legacyInvoice}/payments", new { amount = 700000m, method = "Transfer" });

        var report = (await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}")).GetProperty("data");
        Assert.Equal(1900000m, report.GetProperty("invoicedTotal").GetDecimal());
        Assert.Equal(1100000m, report.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(800000m, report.GetProperty("outstandingTotal").GetDecimal());
        Assert.Equal(100000m, report.GetProperty("discountTotal").GetDecimal());
        var groups = report.GetProperty("byCourse").EnumerateArray().ToArray();
        Assert.Equal(3, groups.Length);
        var group = groups.Single(x => x.GetProperty("courseId").GetInt32() == catalogCourseId);
        Assert.Equal(catalogCourseId, group.GetProperty("courseId").GetInt32());
        Assert.Equal(code, group.GetProperty("courseName").GetString());
        Assert.Equal(900000m, group.GetProperty("invoiced").GetDecimal());
        Assert.Equal(400000m, group.GetProperty("collected").GetDecimal());
        Assert.Equal(500000m, group.GetProperty("outstanding").GetDecimal());
        Assert.Equal(1, group.GetProperty("invoiceCount").GetInt32());
        var other = groups.Single(x => x.GetProperty("outstanding").GetDecimal() == 300000m);
        Assert.Equal(300000m, other.GetProperty("outstanding").GetDecimal());
        Assert.Equal(report.GetProperty("invoiceCount").GetInt32(), groups.Sum(g => g.GetProperty("invoiceCount").GetInt32()));
        Assert.Equal(report.GetProperty("invoicedTotal").GetDecimal(), groups.Sum(g => g.GetProperty("invoiced").GetDecimal()));
        Assert.Equal(report.GetProperty("outstandingTotal").GetDecimal(), groups.Sum(g => g.GetProperty("outstanding").GetDecimal()));
        Assert.True(report.GetProperty("byCourse").GetArrayLength() > 0);

        var outside = (await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}&from=2000-01-01&to=2000-01-31")).GetProperty("data");
        Assert.Equal(0m, outside.GetProperty("paidTotal").GetDecimal());
        Assert.True(JsonElement.DeepEquals(report.GetProperty("byCourse"), outside.GetProperty("byCourse")));
        await Send(HttpMethod.Post, $"/api/Invoices/{directInvoice}/void", new { reason = "Credit test" });
        var afterVoid = (await GetJsonAsync(director, $"/api/Invoices/revenue?termId={termId}")).GetProperty("data");
        Assert.Equal(400000m, afterVoid.GetProperty("creditNoteTotal").GetDecimal());
        Assert.Equal(700000m, afterVoid.GetProperty("netTotal").GetDecimal());
        Assert.Equal(1000000m, afterVoid.GetProperty("invoicedTotal").GetDecimal());
        var remainingGroup = afterVoid.GetProperty("byCourse").EnumerateArray().Single(x => x.GetProperty("courseId").GetInt32() == courseId);
        Assert.Equal(700000m, remainingGroup.GetProperty("invoiced").GetDecimal());
        Assert.Equal(1, remainingGroup.GetProperty("invoiceCount").GetInt32());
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
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Rev",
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

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int termId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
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
