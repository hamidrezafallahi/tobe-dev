using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class InvoiceTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public InvoiceTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P054_Staff_issues_invoice_from_enrollment_using_fee_plan()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, student.Id);
        await PutClassFeeAsync(director, classId, "Morning B1", 2_000_000);

        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();

        var dueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30).ToString("yyyy-MM-dd");
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new
        {
            enrollmentId,
            dueDate
        });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("Issued", data.GetProperty("status").GetString());
        Assert.Equal(enrollmentId, data.GetProperty("enrollmentId").GetInt32());
        Assert.Equal(student.Id, data.GetProperty("studentUserId").GetInt32());
        Assert.Equal(classId, data.GetProperty("classId").GetInt32());
        Assert.Equal(2_000_000, data.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(0, data.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(2_000_000, data.GetProperty("netAmount").GetDecimal());
        Assert.Equal("IRR", data.GetProperty("currency").GetString());
        Assert.Equal(dueDate, data.GetProperty("dueDate").GetString());
        var line = data.GetProperty("lineItems")[0];
        Assert.Equal("Morning B1", line.GetProperty("description").GetString());
        Assert.Equal(2_000_000, line.GetProperty("lineTotal").GetDecimal());

        var list = await GetJsonAsync(director, $"/api/Invoices?classId={classId}");
        Assert.Single(list.GetProperty("data").EnumerateArray());
        var byId = await GetJsonAsync(director, $"/api/Invoices/{data.GetProperty("id").GetInt32()}");
        Assert.Equal("Issued", byId.GetProperty("data").GetProperty("status").GetString());
    }

    [Fact]
    public async Task P054_Uses_course_term_fee_when_class_has_no_override()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var (courseId, classId, termId) = await SeedCourseClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, student.Id);

        using var putFee = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            courseId,
            termId,
            title = "Term fee",
            amount = 1_250_000
        });
        (await _client.SendAsync(putFee)).EnsureSuccessStatusCode();

        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        var res = await _client.SendAsync(issue);
        res.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(1_250_000, data.GetProperty("netAmount").GetDecimal());
        Assert.Equal("Term fee", data.GetProperty("lineItems")[0].GetProperty("description").GetString());
    }

    [Fact]
    public async Task P054_Rejects_missing_fee_plan_and_duplicate_issue()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, student.Id);
        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();

        using var missing = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(missing)).StatusCode);

        await PutClassFeeAsync(director, classId, "Fee", 100_000);
        using var first = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        (await _client.SendAsync(first)).EnsureSuccessStatusCode();
        using var second = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(second)).StatusCode);
    }

    [Fact]
    public async Task P054_Teacher_and_student_cannot_issue()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var studentToken = await LoginAsync("student@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var student = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, student.Id);
        await PutClassFeeAsync(director, classId, "Fee", 50_000);
        var enrollments = await GetJsonAsync(director, $"/api/Classes/{classId}/enrollments");
        var enrollmentId = enrollments.GetProperty("data")[0].GetProperty("id").GetInt32();

        using var teacherPut = AuthedJson(teacher, HttpMethod.Post, "/api/Invoices", new { enrollmentId });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherPut)).StatusCode);

        using var studentGet = new HttpRequestMessage(HttpMethod.Get, "/api/Invoices");
        studentGet.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(studentGet)).StatusCode);
    }

    private async Task PutClassFeeAsync(string token, int classId, string title, decimal amount)
    {
        using var req = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title,
            amount
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"inv{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName = "Invoice Student",
            password = "Student#12345",
            role = "Student"
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (id, email);
    }

    private async Task<(int CourseId, int ClassId, int TermId)> SeedCourseClassAsync(
        string token,
        int teacherUserId)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(token, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Inv {suffix}",
            code = $"I{suffix}"[..8]
        });
        var programId = JsonDocument.Parse(await (await _client.SendAsync(createProgram)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = "Invoice Course",
            levelCode = "B1",
            defaultCapacity = 8,
            defaultDurationMinutes = 60
        });
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();

        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var createClass = AuthedJson(token, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new
        {
            termId,
            teacherUserId
        });
        var classId = JsonDocument.Parse(await (await _client.SendAsync(createClass)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (courseId, classId, termId);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Inv {Guid.NewGuid():N}"[..14],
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
