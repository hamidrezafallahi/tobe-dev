using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Gradebook;
using Xunit;

namespace LanguageInstitute.Tests;

public class GradebookCsvTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public GradebookCsvTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public void P044_Csv_quotes_commas_and_keeps_header()
    {
        var csv = GradebookCsvBuilder.ToCsv(new ClassGradebookDto(
            7,
            "B1, Evening",
            new GradebookWeightsDto(20, 40, 40, "Default"),
            [
                new GradebookRowDto(
                    42,
                    "Ali, Reza",
                    "ali@institute.local",
                    null,
                    80,
                    null,
                    32,
                    0,
                    0,
                    1,
                    1,
                    0,
                    0,
                    "Completed")
            ]));

        Assert.StartsWith(
            "ClassId,ClassTitle,WeightSource,AttendanceWeight,HomeworkWeight,QuizzesWeight,StudentUserId,StudentName,StudentEmail,AttendancePercent,HomeworkPercent,QuizPercent,FinalPercent,",
            csv);
        Assert.Contains("\"B1, Evening\"", csv);
        Assert.Contains("\"Ali, Reza\"", csv);
        Assert.Contains("42", csv);
        Assert.Contains(",80,", csv);
        Assert.Contains(",32,", csv);
        Assert.Contains(",Completed", csv);
        Assert.DoesNotContain(".xlsx", csv, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task P044_Staff_can_download_gradebook_csv()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var studentId = await FindUserIdAsync(director, "Student");
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, studentId);

        using var csvReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Gradebook/report.csv?classId={classId}");
        csvReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", director);
        var csvRes = await _client.SendAsync(csvReq);
        Assert.Equal(HttpStatusCode.OK, csvRes.StatusCode);
        Assert.Contains("text/csv", csvRes.Content.Headers.ContentType?.MediaType ?? "");
        Assert.Contains("gradebook-class-", csvRes.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "");

        var csv = Encoding.UTF8.GetString(await csvRes.Content.ReadAsByteArrayAsync());
        Assert.Contains("ClassId,ClassTitle,WeightSource", csv);
        Assert.Contains("FinalPercent", csv);
        Assert.Contains(studentId.ToString(), csv);
        Assert.Contains(classId.ToString(), csv);
        Assert.DoesNotContain(".xlsx", csv, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task P044_Teacher_and_Student_cannot_download_csv()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var teacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Gradebook/report.csv?classId={classId}");
        teacherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(teacherReq)).StatusCode);

        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var studentReq = new HttpRequestMessage(HttpMethod.Get, $"/api/Gradebook/report.csv?classId={classId}");
        studentReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(studentReq)).StatusCode);
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var enroll = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"GbCsv {Guid.NewGuid():N}"[..16],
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
