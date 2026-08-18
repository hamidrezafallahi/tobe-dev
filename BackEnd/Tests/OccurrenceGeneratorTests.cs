using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class OccurrenceGeneratorTests : IClassFixture<InstituteApiFactory>
{
    private readonly HttpClient _client;

    public OccurrenceGeneratorTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task P021_Student_cannot_generate_occurrences()
    {
        var student = await LoginAsync("student@institute.local", "ChangeMe!123");
        using var req = AuthedJson(student, HttpMethod.Post, "/api/Occurrences/generate", new
        {
            classId = 1,
            weeksAhead = 4
        });
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task P021_Generate_creates_four_weeks_of_occurrences_in_utc()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        var targetDow = DateTime.UtcNow.DayOfWeek;
        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)targetDow,
            startTime = "10:00:00",
            endTime = "11:30:00",
            roomOrOnlineNote = "Online"
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new
        {
            classId,
            weeksAhead = 4
        });
        var genRes = await _client.SendAsync(gen);
        Assert.Equal(HttpStatusCode.OK, genRes.StatusCode);
        var data = JsonDocument.Parse(await genRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(4, data.GetProperty("createdCount").GetInt32());
        Assert.Equal(0, data.GetProperty("existingSkippedCount").GetInt32());

        var occurrences = data.GetProperty("occurrences").EnumerateArray().ToList();
        Assert.Equal(4, occurrences.Count);
        foreach (var o in occurrences)
        {
            Assert.Equal("Scheduled", o.GetProperty("status").GetString());
            var starts = o.GetProperty("startsAtUtc").GetDateTime().ToUniversalTime();
            var ends = o.GetProperty("endsAtUtc").GetDateTime().ToUniversalTime();
            Assert.True(ends > starts);
            Assert.Equal(targetDow, starts.DayOfWeek);
            Assert.Equal(10, starts.Hour);
            Assert.Equal(0, starts.Minute);
            Assert.Equal(11, ends.Hour);
            Assert.Equal(30, ends.Minute);
        }

        var seqs = occurrences.Select(o => o.GetProperty("sequenceNo").GetInt32()).ToList();
        Assert.Equal(seqs.OrderBy(x => x).ToList(), seqs);
    }

    [Fact]
    public async Task P021_Second_generate_is_idempotent()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)DateTime.UtcNow.AddDays(1).DayOfWeek,
            startTime = "09:00:00",
            endTime = "10:00:00"
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var first = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        var firstRes = await _client.SendAsync(first);
        firstRes.EnsureSuccessStatusCode();
        var firstCreated = JsonDocument.Parse(await firstRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("createdCount").GetInt32();
        Assert.Equal(4, firstCreated);

        using var second = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        var secondRes = await _client.SendAsync(second);
        secondRes.EnsureSuccessStatusCode();
        var secondData = JsonDocument.Parse(await secondRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(0, secondData.GetProperty("createdCount").GetInt32());
        Assert.Equal(4, secondData.GetProperty("existingSkippedCount").GetInt32());
        Assert.Equal(4, secondData.GetProperty("occurrences").GetArrayLength());
    }

    [Fact]
    public async Task P021_Generate_without_schedule_creates_nothing()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);

        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        var res = await _client.SendAsync(gen);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(0, data.GetProperty("createdCount").GetInt32());
    }

    [Fact]
    public async Task P021_Generate_mine_skips_classes_without_schedule()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var emptyClassId = await CreateClassAsync(director, teacherId);
        var readyClassId = await CreateClassAsync(director, teacherId);

        var slot = TestOccurrenceHelper.NextScheduleSlot();
        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId = readyClassId,
            dayOfWeek = slot.DayOfWeek,
            startTime = slot.StartTime,
            endTime = slot.EndTime
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();

        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate-mine", new { weeksAhead = 4 });
        var res = await _client.SendAsync(gen);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean());
        var data = json.GetProperty("data");
        Assert.True(data.GetProperty("createdCount").GetInt32() >= 4);
        Assert.True(data.GetProperty("classesSkippedNoSchedule").GetInt32() >= 1);

        var emptyList = await GetJsonAsync(director, $"/api/Occurrences?classId={emptyClassId}");
        Assert.Equal(0, emptyList.GetProperty("data").GetArrayLength());
        var readyList = await GetJsonAsync(director, $"/api/Occurrences?classId={readyClassId}");
        Assert.True(readyList.GetProperty("data").GetArrayLength() >= 4);
    }

    [Fact]
    public async Task P021_List_occurrences_by_class()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)DateTime.UtcNow.DayOfWeek,
            startTime = "14:00:00",
            endTime = "15:00:00"
        });
        (await _client.SendAsync(sched)).EnsureSuccessStatusCode();
        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        (await _client.SendAsync(gen)).EnsureSuccessStatusCode();

        var list = await GetJsonAsync(director, $"/api/Occurrences?classId={classId}");
        Assert.True(list.GetProperty("data").GetArrayLength() >= 4);
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Occ {Guid.NewGuid():N}"[..14],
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
