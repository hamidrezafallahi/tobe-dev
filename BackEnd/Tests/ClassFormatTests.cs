using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>A class is online or in person, and group, semi-private or private.</summary>
public class ClassFormatTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";

    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public ClassFormatTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task A_new_class_is_online_and_group_unless_told_otherwise()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);

        var created = Data(await PostClassAsync(director, termId, teacherId));
        Assert.Equal("Online", created.GetProperty("deliveryMode").GetString());
        Assert.Equal("Group", created.GetProperty("format").GetString());

        var classId = created.GetProperty("id").GetInt32();
        var fetched = (await GetAsync(director, $"/api/Classes/{classId}")).GetProperty("data");
        Assert.Equal("Online", fetched.GetProperty("deliveryMode").GetString());
        Assert.Equal("Group", fetched.GetProperty("format").GetString());

        var listed = (await GetAsync(director, "/api/Classes")).GetProperty("data").EnumerateArray()
            .Single(c => c.GetProperty("id").GetInt32() == classId);
        Assert.Equal("Online", listed.GetProperty("deliveryMode").GetString());
    }

    [Fact]
    public async Task Each_format_keeps_to_its_seat_limits()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);

        foreach (var (format, capacity, allowed) in new[]
                 {
                     ("Private", 1, true), ("Private", 2, false),
                     ("SemiPrivate", 1, false), ("SemiPrivate", 2, true), ("SemiPrivate", 4, true), ("SemiPrivate", 5, false),
                     ("Group", 1, true), ("Group", 10, true), ("Group", 11, false)
                 })
        {
            var res = await PostClassAsync(director, termId, teacherId, format: format, capacity: capacity);
            Assert.True(allowed == res.IsSuccessStatusCode, $"{format} class with {capacity} seats: {res.StatusCode}");
        }
    }

    [Fact]
    public async Task Unknown_delivery_mode_or_format_is_refused()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostClassAsync(director, termId, teacherId, deliveryMode: "1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostClassAsync(director, termId, teacherId, deliveryMode: "Hybrid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostClassAsync(director, termId, teacherId, format: "Huge")).StatusCode);
    }

    [Fact]
    public async Task A_class_from_a_course_fits_the_course_default_to_its_format()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var courseId = await CreateCourseAsync(director);

        var group = await PostClassFromCourseAsync(director, courseId, termId, teacherId);
        Assert.Equal(8, group.GetProperty("capacity").GetInt32());

        var semi = await PostClassFromCourseAsync(director, courseId, termId, teacherId, "InPerson", "SemiPrivate");
        Assert.Equal(4, semi.GetProperty("capacity").GetInt32());
        Assert.Equal("InPerson", semi.GetProperty("deliveryMode").GetString());
        Assert.Equal("SemiPrivate", semi.GetProperty("format").GetString());

        var one = await PostClassFromCourseAsync(director, courseId, termId, teacherId, format: "Private");
        Assert.Equal(1, one.GetProperty("capacity").GetInt32());
        Assert.Equal("Online", one.GetProperty("deliveryMode").GetString());
    }

    [Fact]
    public async Task Editing_a_class_keeps_what_was_not_sent_and_never_strands_its_students()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId)).GetProperty("id").GetInt32();
        await EnrollAsync(director, classId, await CreateStudentAsync(director));
        await EnrollAsync(director, classId, await CreateStudentAsync(director));

        var semi = await PutClassAsync(director, classId, termId, teacherId, 4, "InPerson", "SemiPrivate");
        Assert.Equal(HttpStatusCode.OK, semi.StatusCode);

        // An older client that sends neither field must not reset them.
        var kept = Data(await PutClassAsync(director, classId, termId, teacherId, 4));
        Assert.Equal("InPerson", kept.GetProperty("deliveryMode").GetString());
        Assert.Equal("SemiPrivate", kept.GetProperty("format").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await PutClassAsync(director, classId, termId, teacherId, 1, format: "Private")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutClassAsync(director, classId, termId, teacherId, 5)).StatusCode);

        var after = (await GetAsync(director, $"/api/Classes/{classId}")).GetProperty("data");
        Assert.Equal("SemiPrivate", after.GetProperty("format").GetString());
        Assert.Equal(4, after.GetProperty("capacity").GetInt32());
    }

    [Fact]
    public async Task A_group_class_cannot_shrink_below_its_students_either()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId)).GetProperty("id").GetInt32();
        await EnrollAsync(director, classId, await CreateStudentAsync(director));
        await EnrollAsync(director, classId, await CreateStudentAsync(director));

        Assert.Equal(HttpStatusCode.BadRequest, (await PutClassAsync(director, classId, termId, teacherId, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutClassAsync(director, classId, termId, teacherId, 2)).StatusCode);
    }

    [Fact]
    public async Task An_in_person_class_has_no_online_room_but_takes_attendance()
    {
        var director = await LoginAsync("director@institute.local");
        var teacher = await LoginAsync("teacher@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId, "InPerson", "Private", 1)).GetProperty("id").GetInt32();
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var occurrenceId = await TestOccurrenceHelper.CreateOccurrenceAsync(_client, director, classId);

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open", new { classId, occurrenceId });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(open)).StatusCode);

        using var mark = AuthedJson(teacher, HttpMethod.Put, "/api/Attendance", new { occurrenceId, studentUserId = studentId, status = "Present" });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(mark)).StatusCode);
    }

    [Fact]
    public async Task A_class_with_an_open_room_cannot_turn_in_person()
    {
        var director = await LoginAsync("director@institute.local");
        var teacher = await LoginAsync("teacher@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId)).GetProperty("id").GetInt32();
        var occurrenceId = await TestOccurrenceHelper.CreateOccurrenceAsync(_client, director, classId);

        using var open = AuthedJson(teacher, HttpMethod.Post, "/api/LiveSessions/open", new { classId, occurrenceId });
        var sessionId = Data(await _client.SendAsync(open)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Conflict, (await PutClassAsync(director, classId, termId, teacherId, 10, "InPerson")).StatusCode);

        using var close = AuthedJson(teacher, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/close", new { });
        (await _client.SendAsync(close)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await PutClassAsync(director, classId, termId, teacherId, 10, "InPerson")).StatusCode);
    }

    [Fact]
    public async Task The_calendar_shows_an_in_person_session_and_its_room()
    {
        var director = await LoginAsync("director@institute.local");
        var teacher = await LoginAsync("teacher@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId, "InPerson")).GetProperty("id").GetInt32();

        var slot = TestOccurrenceHelper.NextScheduleSlot();
        using var schedule = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
        {
            classId,
            dayOfWeek = slot.DayOfWeek,
            startTime = slot.StartTime,
            endTime = slot.EndTime,
            roomOrOnlineNote = "Room 3"
        });
        (await _client.SendAsync(schedule)).EnsureSuccessStatusCode();
        using var generate = AuthedJson(director, HttpMethod.Post, "/api/Occurrences/generate", new { classId, weeksAhead = 2 });
        (await _client.SendAsync(generate)).EnsureSuccessStatusCode();

        var from = Uri.EscapeDataString(DateTime.UtcNow.AddDays(-1).ToString("O"));
        var to = Uri.EscapeDataString(DateTime.UtcNow.AddDays(21).ToString("O"));
        var session = (await GetAsync(teacher, $"/api/Occurrences/mine?fromUtc={from}&toUtc={to}")).GetProperty("data")
            .EnumerateArray().First(o => o.GetProperty("classId").GetInt32() == classId);
        Assert.Equal("InPerson", session.GetProperty("deliveryMode").GetString());
        Assert.Equal("Room 3", session.GetProperty("place").GetString());
    }

    [Fact]
    public async Task Turning_a_class_in_person_drops_the_old_online_place_but_keeps_a_real_room()
    {
        var director = await LoginAsync("director@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var classId = Data(await PostClassAsync(director, termId, teacherId)).GetProperty("id").GetInt32();

        foreach (var note in new[] { "آنلاین", "Room 7" })
        {
            var slot = TestOccurrenceHelper.NextScheduleSlot();
            using var schedule = AuthedJson(director, HttpMethod.Post, "/api/Schedules", new
            {
                classId,
                dayOfWeek = slot.DayOfWeek,
                startTime = slot.StartTime,
                endTime = slot.EndTime,
                roomOrOnlineNote = note
            });
            (await _client.SendAsync(schedule)).EnsureSuccessStatusCode();
        }

        Assert.Equal(HttpStatusCode.OK, (await PutClassAsync(director, classId, termId, teacherId, 10, "InPerson")).StatusCode);

        var places = (await GetAsync(director, $"/api/Classes/{classId}/schedules")).GetProperty("data").EnumerateArray()
            .Select(s => s.GetProperty("roomOrOnlineNote").GetString())
            .ToList();
        Assert.Contains("Room 7", places);
        Assert.Contains(null, places);
        Assert.DoesNotContain("آنلاین", places);
    }

    [Fact]
    public async Task A_past_in_person_session_reminds_the_teacher_to_take_attendance()
    {
        var director = await LoginAsync("director@institute.local");
        var teacher = await LoginAsync("teacher@institute.local");
        var (termId, teacherId) = await ContextAsync(director);
        var withStudent = Data(await PostClassAsync(director, termId, teacherId, "InPerson")).GetProperty("id").GetInt32();
        await EnrollAsync(director, withStudent, await CreateStudentAsync(director));
        var empty = Data(await PostClassAsync(director, termId, teacherId, "InPerson")).GetProperty("id").GetInt32();
        var online = Data(await PostClassAsync(director, termId, teacherId)).GetProperty("id").GetInt32();
        await EnrollAsync(director, online, await CreateStudentAsync(director));

        await SeedOccurrenceAsync(withStudent, DateTime.UtcNow.AddHours(-4));
        await SeedOccurrenceAsync(empty, DateTime.UtcNow.AddHours(-4));
        await SeedOccurrenceAsync(online, DateTime.UtcNow.AddHours(-4));

        var todo = (await GetAsync(teacher, "/api/TeacherDashboard")).GetProperty("data").GetProperty("todo").EnumerateArray()
            .Where(t => t.GetProperty("kind").GetString() == "attendance")
            .Select(t => t.GetProperty("classId").GetInt32())
            .ToList();
        Assert.Contains(withStudent, todo);
        Assert.DoesNotContain(empty, todo);
        Assert.DoesNotContain(online, todo);
    }

    [Fact]
    public async Task Private_classes_stay_off_the_public_site_and_the_others_say_how_they_run()
    {
        var director = await LoginAsync("director@institute.local");
        var (_, teacherId) = await ContextAsync(director);
        var termId = await CreateCurrentTermAsync(director);
        var courseId = await CreateCourseAsync(director);
        using var publish = AuthedJson(director, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile", new
        {
            language = "English",
            shortDescription = "Short",
            teachingModes = new[] { "Group", "InPerson" },
            isPublished = true
        });
        (await _client.SendAsync(publish)).EnsureSuccessStatusCode();

        var group = (await PostClassFromCourseAsync(director, courseId, termId, teacherId)).GetProperty("id").GetInt32();
        var semi = (await PostClassFromCourseAsync(director, courseId, termId, teacherId, "InPerson", "SemiPrivate")).GetProperty("id").GetInt32();
        var one = (await PostClassFromCourseAsync(director, courseId, termId, teacherId, format: "Private")).GetProperty("id").GetInt32();
        foreach (var classId in new[] { group, semi, one })
            await SeedOccurrenceAsync(classId, DateTime.UtcNow.AddHours(2));

        var card = (await GetAnonAsync("/api/PublicCourses")).GetProperty("data").EnumerateArray()
            .Single(c => c.GetProperty("id").GetInt32() == courseId);
        Assert.Equal(2, card.GetProperty("openClassCount").GetInt32());
        Assert.Equal(["InPerson", "Group"], card.GetProperty("teachingModes").EnumerateArray().Select(m => m.GetString()));

        var open = (await GetAnonAsync($"/api/PublicCourses/{courseId}")).GetProperty("data").GetProperty("openClasses")
            .EnumerateArray().ToList();
        Assert.Equal(new[] { group, semi }.Order(), open.Select(c => c.GetProperty("id").GetInt32()).Order());
        var listed = open.Single(c => c.GetProperty("id").GetInt32() == semi);
        Assert.Equal("InPerson", listed.GetProperty("deliveryMode").GetString());
        Assert.Equal("SemiPrivate", listed.GetProperty("format").GetString());

        var from = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var schedule = (await GetAnonAsync($"/api/PublicSchedule?from={from}")).GetProperty("data").GetProperty("items")
            .EnumerateArray().ToList();
        Assert.Contains(schedule, i => i.GetProperty("classId").GetInt32() == group);
        Assert.DoesNotContain(schedule, i => i.GetProperty("classId").GetInt32() == one);
        var inPerson = schedule.First(i => i.GetProperty("classId").GetInt32() == semi);
        Assert.Equal("InPerson", inPerson.GetProperty("deliveryMode").GetString());
        Assert.Equal("SemiPrivate", inPerson.GetProperty("format").GetString());
    }

    [Fact]
    public async Task A_full_private_class_is_not_reported_as_almost_full()
    {
        var director = await LoginAsync("director@institute.local");
        var staff = await LoginAsync("staff@institute.local");
        var termId = await CreateCurrentTermAsync(director);
        var (_, teacherId) = await ContextAsync(director);

        var one = Data(await PostClassAsync(director, termId, teacherId, format: "Private", capacity: 1)).GetProperty("id").GetInt32();
        var two = Data(await PostClassAsync(director, termId, teacherId, format: "SemiPrivate", capacity: 2)).GetProperty("id").GetInt32();
        await EnrollAsync(director, one, await CreateStudentAsync(director));
        await EnrollAsync(director, two, await CreateStudentAsync(director));
        await EnrollAsync(director, two, await CreateStudentAsync(director));

        var almostFull = (await GetAsync(staff, "/api/StaffDashboard")).GetProperty("data").GetProperty("almostFull")
            .EnumerateArray().Select(c => c.GetProperty("classId").GetInt32()).ToList();
        Assert.DoesNotContain(one, almostFull);
    }

    [Fact]
    public async Task A_learner_can_ask_for_an_in_person_class()
    {
        var before = _factory.SmsSender.Sent.Count;
        var res = await _client.PostAsJsonAsync("/api/PlacementRequests", new
        {
            firstName = "Sara",
            lastName = "Ahmadi",
            phone = "09121112233",
            age = 30,
            language = "English",
            preferredMode = "InPerson"
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("حضوری", _factory.SmsSender.Sent.Skip(before).Single().Text);

        var staff = await LoginAsync("staff@institute.local");
        var first = (await GetAsync(staff, "/api/PlacementRequests")).GetProperty("data").GetProperty("items").EnumerateArray().First();
        Assert.Equal("InPerson", first.GetProperty("preferredMode").GetString());
    }

    private async Task SeedOccurrenceAsync(int classId, DateTime startsAtUtc)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ClassSessionOccurrences.Add(ClassSessionOccurrence.Create(classId, startsAtUtc, startsAtUtc.AddHours(1), 1));
        await db.SaveChangesAsync();
    }

    private async Task<(int TermId, int TeacherId)> ContextAsync(string director)
    {
        var termId = (await GetAsync(director, "/api/Terms")).GetProperty("data")[0].GetProperty("id").GetInt32();
        var teacherId = (await GetAsync(director, "/api/Users?role=Teacher")).GetProperty("data")[0].GetProperty("id").GetInt32();
        return (termId, teacherId);
    }

    private async Task<int> CreateCurrentTermAsync(string token)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Terms", new
        {
            name = "Current term",
            code = $"T{Guid.NewGuid():N}"[..10],
            startDate = today.AddDays(-7).ToString("yyyy-MM-dd"),
            endDate = today.AddDays(60).ToString("yyyy-MM-dd")
        });
        return Data(await _client.SendAsync(req)).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateCourseAsync(string token)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var program = AuthedJson(token, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Format {suffix}",
            code = $"FM{suffix}"[..8],
            description = "Class format program"
        });
        var programId = Data(await _client.SendAsync(program)).GetProperty("id").GetInt32();

        using var course = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = $"Course {suffix}",
            levelCode = "B1",
            defaultCapacity = 8,
            defaultDurationMinutes = 90
        });
        return Data(await _client.SendAsync(course)).GetProperty("id").GetInt32();
    }

    private async Task<HttpResponseMessage> PostClassAsync(
        string token, int termId, int teacherId, string? deliveryMode = null, string? format = null, int capacity = 10)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new
        {
            title = $"Format {Guid.NewGuid():N}"[..17],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity,
            deliveryMode,
            format
        });
        return await _client.SendAsync(req);
    }

    private async Task<JsonElement> PostClassFromCourseAsync(
        string token, int courseId, int termId, int teacherId, string? deliveryMode = null, string? format = null)
    {
        using var req = AuthedJson(token, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new
        {
            termId,
            teacherUserId = teacherId,
            deliveryMode,
            format
        });
        return Data(await _client.SendAsync(req));
    }

    private async Task<HttpResponseMessage> PutClassAsync(
        string token, int classId, int termId, int teacherId, int capacity, string? deliveryMode = null, string? format = null)
    {
        using var req = AuthedJson(token, HttpMethod.Put, $"/api/Classes/{classId}", new
        {
            title = "Edited class",
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity,
            isActive = true,
            deliveryMode,
            format
        });
        return await _client.SendAsync(req);
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateStudentAsync(string token)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email = $"fmt{Guid.NewGuid():N}"[..12] + "@institute.local",
            fullName = "Format Student",
            password = "Student#12345",
            role = "Student"
        });
        return Data(await _client.SendAsync(req)).GetProperty("id").GetInt32();
    }

    private async Task<string> LoginAsync(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password = Pw });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task<JsonElement> GetAnonAsync(string url)
    {
        var res = await _client.GetAsync(url);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
    }

    private static JsonElement Data(HttpResponseMessage res)
    {
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(res.Content.ReadAsStringAsync().GetAwaiter().GetResult()).RootElement.GetProperty("data");
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
