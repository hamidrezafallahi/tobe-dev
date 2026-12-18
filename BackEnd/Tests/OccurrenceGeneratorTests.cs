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
        // Isolate this teacher from other schedule fixtures; keep the actual conflict rule.
        var suffix = Guid.NewGuid().ToString("N");
        using var teacher = AuthedJson(director, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{suffix}",
    email = $"occmine{suffix}@institute.local",
    firstName = "Occurrence",
    lastName = "Mine Teacher",
    password = "Teacher#12345",
    role = "Teacher",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        using var teacherResponse = await _client.SendAsync(teacher);
        Assert.True(teacherResponse.IsSuccessStatusCode, await teacherResponse.Content.ReadAsStringAsync());
        var teacherId = JsonDocument.Parse(await teacherResponse.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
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
        // Use an isolated teacher so this fixed slot cannot collide with other fixture classes.
        var suffix = Guid.NewGuid().ToString("N");
        using var teacher = AuthedJson(director, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{suffix}",
    email = $"occ{suffix}@institute.local",
    firstName = "Occurrence",
    lastName = "List Teacher",
    password = "Teacher#12345",
    role = "Teacher",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        using var teacherResponse = await _client.SendAsync(teacher);
        Assert.True(teacherResponse.IsSuccessStatusCode, await teacherResponse.Content.ReadAsStringAsync());
        var teacherId = JsonDocument.Parse(await teacherResponse.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var classId = await CreateClassAsync(director, teacherId);
        using var sched = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = (int)DateTime.UtcNow.DayOfWeek,
            startTime = "14:00:00",
            endTime = "15:00:00"
        });
        using var scheduleResponse = await _client.SendAsync(sched);
        Assert.True(scheduleResponse.IsSuccessStatusCode, await scheduleResponse.Content.ReadAsStringAsync());
        using var gen = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4 });
        using var generateResponse = await _client.SendAsync(gen);
        Assert.True(generateResponse.IsSuccessStatusCode, await generateResponse.Content.ReadAsStringAsync());

        var list = await GetJsonAsync(director, $"/api/Occurrences?classId={classId}");
        Assert.True(list.GetProperty("data").GetArrayLength() >= 4);
    }

    [Fact]
    public async Task Planned_class_caps_all_windows_and_preserves_cancelled_history()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var (classId, termId) = await CreatePlannedClassAsync(director, start, start.AddDays(40), 2);
        var dow = (int)start.DayOfWeek;
        using var badSchedule = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId, dayOfWeek = dow, startTime = "10:00:00", endTime = "11:00:00"
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(badSchedule)).StatusCode);
        await AddPlannedScheduleAsync(director, classId, start);
        using var overlap = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId, dayOfWeek = dow, startTime = "11:00:00", endTime = "12:30:00"
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(overlap)).StatusCode);

        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        using var denied = AuthedJson(teacher, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4, fromDateUtc = start });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(denied)).StatusCode);

        using var deniedSummary = new HttpRequestMessage(HttpMethod.Get, $"/api/Occurrences/planning-summary?classId={classId}");
        deniedSummary.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(deniedSummary)).StatusCode);
        using var deniedSchedule = AuthedJson(teacher, HttpMethod.Post, "/api/Schedules", new
        { classId, dayOfWeek = dow, startTime = "14:00:00", endTime = "15:30:00" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(deniedSchedule)).StatusCode);
        var initialSummary = (await GetJsonAsync(director, $"/api/Occurrences/planning-summary?classId={classId}")).GetProperty("data");
        Assert.Equal(2, initialSummary.GetProperty("remainingSessionCount").GetInt32());
        Assert.Equal(90, initialSummary.GetProperty("sessionDurationMinutes").GetInt32());

        var first = await GeneratePlannedAsync(director, classId, start, 4);
        Assert.Equal(2, first.GetProperty("createdCount").GetInt32());
        Assert.Equal(0, first.GetProperty("remainingSessionCount").GetInt32());
        Assert.Equal(2, first.GetProperty("nonCancelledSessionCount").GetInt32());
        var firstRows = first.GetProperty("occurrences").EnumerateArray().ToArray();
        Assert.Equal(2, firstRows.Length);
        Assert.All(firstRows, row => Assert.Equal(90, (row.GetProperty("endsAtUtc").GetDateTime() -
            row.GetProperty("startsAtUtc").GetDateTime()).TotalMinutes));
        var repeat = await GeneratePlannedAsync(director, classId, start, 4);
        Assert.Equal(0, repeat.GetProperty("createdCount").GetInt32());
        Assert.Equal(2, repeat.GetProperty("existingSkippedCount").GetInt32());
        var later = await GeneratePlannedAsync(director, classId, start.AddDays(14), 3);
        Assert.Equal(0, later.GetProperty("createdCount").GetInt32());

        var firstId = firstRows[0].GetProperty("id").GetInt32();
        var makeupStart = DateTime.SpecifyKind(start.AddDays(2).ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);
        using var exceeds = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/makeup", new
        { classId, startsAtUtc = makeupStart, endsAtUtc = makeupStart.AddMinutes(90), title = "Replacement" });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(exceeds)).StatusCode);
        using var cancel = AuthedJson(director, HttpMethod.Post, $"/api/Occurrences/{firstId}/cancel", new { });
        (await _client.SendAsync(cancel)).EnsureSuccessStatusCode();
        var cancelledSummary = (await GetJsonAsync(director, $"/api/Occurrences/planning-summary?classId={classId}")).GetProperty("data");
        Assert.Equal(1, cancelledSummary.GetProperty("remainingSessionCount").GetInt32());
        Assert.Equal(1, cancelledSummary.GetProperty("cancelledSessionCount").GetInt32());
        using var makeup = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/makeup", new
        { classId, startsAtUtc = makeupStart, endsAtUtc = makeupStart.AddMinutes(90), title = "Replacement" });
        var makeupResponse = await _client.SendAsync(makeup);
        makeupResponse.EnsureSuccessStatusCode();
        var replacement = JsonDocument.Parse(await makeupResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.True(replacement.GetProperty("isMakeup").GetBoolean());
        Assert.Equal(3, replacement.GetProperty("sequenceNo").GetInt32());
        var after = await GeneratePlannedAsync(director, classId, start, 4);
        Assert.Equal(0, after.GetProperty("createdCount").GetInt32());
        Assert.Equal(2, after.GetProperty("nonCancelledSessionCount").GetInt32());
        var finalSummary = (await GetJsonAsync(director, $"/api/Occurrences/planning-summary?classId={classId}")).GetProperty("data");
        Assert.Equal(0, finalSummary.GetProperty("remainingSessionCount").GetInt32());
        Assert.Equal(2, finalSummary.GetProperty("nonCancelledSessionCount").GetInt32());
        var rows = after.GetProperty("occurrences").EnumerateArray().ToArray();
        Assert.Equal(3, rows.Length);
        Assert.Equal("Cancelled", rows.Single(x => x.GetProperty("id").GetInt32() == firstId).GetProperty("status").GetString());

        using var lowerPlan = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{classId}", new
        { title = "Planned class", level = "A2", termId, capacity = 8, isActive = true, plannedSessionCount = 1 });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(lowerPlan)).StatusCode);
    }

    [Fact]
    public async Task Planned_class_clamps_to_inclusive_term_and_rejects_closed_term()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var (classId, termId) = await CreatePlannedClassAsync(director, start, start.AddDays(7), 5);
        await AddPlannedScheduleAsync(director, classId, start);
        var result = await GeneratePlannedAsync(director, classId, start.AddDays(-1), 12);
        Assert.Equal(start.ToString("yyyy-MM-dd"), result.GetProperty("fromDateUtc").GetString());
        Assert.Equal(start.AddDays(8).ToString("yyyy-MM-dd"), result.GetProperty("toDateExclusiveUtc").GetString());
        Assert.Equal(2, result.GetProperty("createdCount").GetInt32());
        Assert.Equal(3, result.GetProperty("remainingSessionCount").GetInt32());
        using var outside = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4, fromDateUtc = start.AddDays(8) });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(outside)).StatusCode);
        using var close = AuthedJson(director, HttpMethod.Post, $"/api/Terms/{termId}/close", new { });
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();
        using var closed = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 4, fromDateUtc = start });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(closed)).StatusCode);
    }

    [Fact]
    public async Task Planned_generation_does_not_partially_save_a_rejected_class_in_bulk()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var (badId, termId) = await CreatePlannedClassAsync(director, start, start.AddDays(30), 4);
        var (goodId, _) = await CreatePlannedClassAsync(director, start, start.AddDays(30), 2);
        await AddPlannedScheduleAsync(director, badId, start);
        await AddPlannedScheduleAsync(director, goodId, start);
        using var changeDuration = AuthedJson(director, HttpMethod.Put, $"/api/Classes/{badId}", new
        { title = "Planned class", level = "A2", termId, capacity = 8, isActive = true, sessionDurationMinutes = 60 });
        (await _client.SendAsync(changeDuration)).EnsureSuccessStatusCode();
        using var bulk = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate-mine", new { weeksAhead = 4, fromDateUtc = start });
        var response = await _client.SendAsync(bulk);
        response.EnsureSuccessStatusCode();
        var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Contains(data.GetProperty("failures").EnumerateArray(), x => x.GetProperty("classId").GetInt32() == badId);
        Assert.Empty((await GetJsonAsync(director, $"/api/Occurrences?classId={badId}")).GetProperty("data").EnumerateArray());
        Assert.Equal(2, (await GetJsonAsync(director, $"/api/Occurrences?classId={goodId}")).GetProperty("data").GetArrayLength());
    }

    private async Task<(int ClassId, int TermId)> CreatePlannedClassAsync(string token, DateOnly start, DateOnly end, int count)
    {
        var code = $"PC{Guid.NewGuid():N}"[..12];
        using var term = AuthedJson(token, HttpMethod.Post, "/api/Terms", new { name = code, code, startDate = start, endDate = end });
        var termResponse = await _client.SendAsync(term);
        termResponse.EnsureSuccessStatusCode();
        var termId = JsonDocument.Parse(await termResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var program = AuthedJson(token, HttpMethod.Post, "/api/Courses", new { name = code, code });
        var programResponse = await _client.SendAsync(program);
        programResponse.EnsureSuccessStatusCode();
        var catalogCourseId = JsonDocument.Parse(await programResponse.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using var create = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        { title = code, level = "A2", termId, courseId = catalogCourseId, capacity = 8, plannedSessionCount = count, sessionDurationMinutes = 90 });
        var response = await _client.SendAsync(create);
        response.EnsureSuccessStatusCode();
        return (JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32(), termId);
    }

    private async Task AddPlannedScheduleAsync(string token, int classId, DateOnly day)
    {
        using var schedule = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
        { classId, dayOfWeek = (int)day.DayOfWeek, startTime = "10:00:00", endTime = "11:30:00" });
        (await _client.SendAsync(schedule)).EnsureSuccessStatusCode();
    }

    private async Task<JsonElement> GeneratePlannedAsync(string token, int classId, DateOnly start, int weeks)
    {
        using var generate = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = weeks, fromDateUtc = start });
        var response = await _client.SendAsync(generate);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
    }

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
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
