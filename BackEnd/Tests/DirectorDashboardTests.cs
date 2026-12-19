using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>P096 — Director term snapshot: capacity, attendance, collections, simple churn.</summary>
public class DirectorDashboardTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public DirectorDashboardTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P096_Director_sees_capacity_attendance_collections_churn()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var termId = await CreateTermAsync(director);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId, termId, capacity: 10);
        var stay = await CreateStudentAsync(director, "Stay");
        var leave = await CreateStudentAsync(director, "Leave");
        var stayEnrollmentId = await EnrollAsync(director, classId, stay);
        var leaveEnrollmentId = await EnrollAsync(director, classId, leave);

        await PutClassFeeAsync(director, classId, 100_000);
        using var issue = AuthedJson(director, HttpMethod.Post, "/api/Invoices", new { enrollmentId = stayEnrollmentId });
        var invoiceId = JsonDocument.Parse(await (await _client.SendAsync(issue)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var pay = AuthedJson(director, HttpMethod.Post, $"/api/Invoices/{invoiceId}/payments", new
        {
            amount = 40_000,
            method = "Cash"
        });
        (await _client.SendAsync(pay)).EnsureSuccessStatusCode();

        var occurrenceId = await GenerateOneOccurrenceAsync(director, classId);
        using var mark = AuthedJson(director, HttpMethod.Put, "/api/Attendance", new
        {
            occurrenceId,
            studentUserId = stay,
            status = "Present"
        });
        (await _client.SendAsync(mark)).EnsureSuccessStatusCode();

        using var drop = AuthedJson(director, HttpMethod.Post, $"/api/Classes/enrollments/{leaveEnrollmentId}/drop", new
        {
            note = "P096 churn"
        });
        (await _client.SendAsync(drop)).EnsureSuccessStatusCode();

        var json = await GetJsonAsync(director, $"/api/DirectorDashboard?termId={termId}");
        var data = json.GetProperty("data");
        Assert.Equal(termId, data.GetProperty("termId").GetInt32());

        var capacity = data.GetProperty("capacity");
        Assert.Equal(1, capacity.GetProperty("classCount").GetInt32());
        Assert.Equal(10, capacity.GetProperty("seatCapacity").GetInt32());
        Assert.Equal(1, capacity.GetProperty("activeSeats").GetInt32());
        Assert.Equal(10, capacity.GetProperty("fillPercent").GetInt32());

        var attendance = data.GetProperty("attendance");
        Assert.True(attendance.GetProperty("occurrenceCount").GetInt32() >= 1);
        Assert.True(attendance.GetProperty("markedCount").GetInt32() >= 1);
        Assert.True(attendance.GetProperty("presentOrExcusedCount").GetInt32() >= 1);
        Assert.Equal(100, attendance.GetProperty("percent").GetInt32());

        var collections = data.GetProperty("collections");
        Assert.Equal("IRR", collections.GetProperty("currency").GetString());
        Assert.Equal(100_000, collections.GetProperty("invoicedNet").GetDecimal());
        Assert.Equal(40_000, collections.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(60_000, collections.GetProperty("remaining").GetDecimal());
        Assert.Equal(0, collections.GetProperty("overdueCount").GetInt32());

        var churn = data.GetProperty("churn");
        Assert.Equal(1, churn.GetProperty("active").GetInt32());
        Assert.Equal(1, churn.GetProperty("dropped").GetInt32());
        Assert.Equal(50, churn.GetProperty("churnPercent").GetInt32());

        var row = Assert.Single(data.GetProperty("classes").EnumerateArray());
        Assert.Equal(classId, row.GetProperty("classId").GetInt32());
        Assert.Equal(1, row.GetProperty("activeSeats").GetInt32());
        Assert.Equal(1, row.GetProperty("dropped").GetInt32());
        Assert.Equal(60_000, row.GetProperty("remaining").GetDecimal());
        Assert.False(row.GetProperty("atRisk").GetBoolean());

        // Developer has full ops access, this dashboard included.
        var developer = await LoginAsync("developer@institute.local", "ChangeMe!123");
        using var devReq = AuthedGet(developer, $"/api/DirectorDashboard?termId={termId}");
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(devReq)).StatusCode);
    }

    [Theory]
    [InlineData("student@institute.local")]
    [InlineData("teacher@institute.local")]
    [InlineData("staff@institute.local")]
    public async Task P096_Student_teacher_staff_cannot_read_dashboard(string email)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var terms = await GetJsonAsync(director, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();

        var token = await LoginAsync(email, "ChangeMe!123");
        using var req = AuthedGet(token, $"/api/DirectorDashboard?termId={termId}");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P096_Unknown_term_is_not_found()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        using var req = AuthedGet(director, "/api/DirectorDashboard?termId=999999");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    private async Task<int> CreateTermAsync(string token)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3));
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = $"Dash {suffix}",
            code = $"DS{suffix}"[..10],
            startDate = start.ToString("yyyy-MM-dd"),
            endDate = end.ToString("yyyy-MM-dd")
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int termId, int capacity)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Dash {Guid.NewGuid():N}"[..14],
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

    private async Task<int> CreateStudentAsync(string token, string name)
    {
        var email = $"dsh{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = (name).Split(' ', 2)[0],
    lastName = (name).Contains(' ') ? (name)[((name).IndexOf(' ') + 1)..] : "Fixture",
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

    private async Task<int> EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        var res = await _client.SendAsync(enroll);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task PutClassFeeAsync(string token, int classId, decimal amount)
    {
        using var fee = AuthedJson(token, HttpMethod.Put, "/api/FeePlans", new
        {
            classId,
            title = "Dash fee",
            amount
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
    }

    private async Task<int> GenerateOneOccurrenceAsync(string token, int classId)
    {
        var slot = TestOccurrenceHelper.NextScheduleSlot();
        using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = slot.DayOfWeek,
            startTime = slot.StartTime,
            endTime = slot.EndTime
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        var genRes = await _client.SendAsync(gen);
        genRes.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await genRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("occurrences")[0].GetProperty("id").GetInt32();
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
        using var req = AuthedGet(token, url);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private static HttpRequestMessage AuthedGet(string token, string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
