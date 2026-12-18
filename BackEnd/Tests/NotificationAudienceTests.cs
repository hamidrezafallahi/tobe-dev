using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public class NotificationAudienceTests : IClassFixture<InstituteApiFactory>
{
    private const string Password = "Student#12345";
    private readonly HttpClient _client;

    public NotificationAudienceTests(InstituteApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Teacher_announcement_reaches_only_students_of_that_class()
    {
        var f = await ArrangeAsync();
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var marker = Marker();

        var res = await PostAsync(teacher, "/api/Announcements", new { classId = f.ClassA, body = marker });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        Assert.True(await HasNotificationAsync(f.StudentA.Email, marker));
        Assert.False(await HasNotificationAsync(f.StudentB.Email, marker));
        Assert.False(await HasNotificationAsync(f.Outsider.Email, marker));
    }

    [Fact]
    public async Task Class_announcement_title_defaults_and_can_be_edited()
    {
        var f = await ArrangeAsync();
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var plain = Marker();
        var titled = Marker();

        (await PostAsync(teacher, "/api/Announcements", new { classId = f.ClassA, body = plain })).EnsureSuccessStatusCode();
        (await PostAsync(teacher, "/api/Announcements", new { classId = f.ClassA, body = titled, title = "  تغییر ساعت  " })).EnsureSuccessStatusCode();

        var items = await NotificationsAsync(f.StudentA.Email);
        Assert.Equal("اعلان کلاس", items.Single(n => n.GetProperty("body").GetString()!.EndsWith(plain)).GetProperty("title").GetString());
        var edited = items.Single(n => n.GetProperty("body").GetString()!.EndsWith(titled));
        Assert.Equal("تغییر ساعت", edited.GetProperty("title").GetString());
        Assert.Contains(" · ", edited.GetProperty("body").GetString());

        var tooLong = await PostAsync(teacher, "/api/Announcements", new { classId = f.ClassA, body = "x", title = new string('t', 121) });
        Assert.NotEqual(HttpStatusCode.OK, tooLong.StatusCode);
    }

    [Theory]
    [InlineData("Class", true, false, false, false)]
    [InlineData("Course", true, true, false, false)]
    [InlineData("Course", true, true, true, true)]
    public async Task Broadcast_reaches_only_the_chosen_group(string audience, bool a, bool b, bool outsider, bool includeDirectClass)
    {
        var f = await ArrangeAsync();
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        (int Id, string Email)? unrelated = null;
        if (includeDirectClass)
        {
            var teacherId = (await GetDataAsync(director, "/api/Users?role=Teacher"))[0].GetProperty("id").GetInt32();
            var classId = await CreateClassAsync(director, teacherId, null, f.CourseId);
            (await PostAsync(director, $"/api/Classes/{classId}/enroll", new { studentUserId = f.Outsider.Id })).EnsureSuccessStatusCode();
            unrelated = await CreateStudentAsync(director);
        }
        var targetId = audience switch { "Class" => f.ClassA, "Course" => f.CourseId, _ => f.CourseId };
        var marker = Marker();

        var count = await GetDataAsync(director, $"/api/NotificationBroadcasts/audience-count?audience={audience}&targetId={targetId}");
        var expected = (a ? 1 : 0) + (b ? 1 : 0) + (outsider ? 1 : 0);
        Assert.Equal(expected, count.GetProperty("recipientCount").GetInt32());

        var res = await PostAsync(director, "/api/NotificationBroadcasts", new { audience, targetId, title = "عنوان", body = marker });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var sent = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(expected, sent.GetProperty("recipientCount").GetInt32());
        Assert.Equal(audience, sent.GetProperty("audience").GetString());

        Assert.Equal(a, await HasNotificationAsync(f.StudentA.Email, marker));
        Assert.Equal(b, await HasNotificationAsync(f.StudentB.Email, marker));
        Assert.Equal(outsider, await HasNotificationAsync(f.Outsider.Email, marker));
        if (unrelated is { } other)
            Assert.False(await HasNotificationAsync(other.Email, marker));
    }

    [Fact]
    public async Task Broadcast_to_all_students_skips_staff_and_to_all_users_reaches_them()
    {
        var f = await ArrangeAsync();
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var students = Marker();
        var everyone = Marker();

        (await PostAsync(director, "/api/NotificationBroadcasts", new { audience = "AllStudents", body = students })).EnsureSuccessStatusCode();
        (await PostAsync(director, "/api/NotificationBroadcasts", new { audience = "AllUsers", body = everyone })).EnsureSuccessStatusCode();

        Assert.True(await HasNotificationAsync(f.Outsider.Email, students));
        Assert.False(await HasNotificationAsync("teacher@institute.local", students, "ChangeMe!123"));
        Assert.True(await HasNotificationAsync(f.Outsider.Email, everyone));
        Assert.True(await HasNotificationAsync("teacher@institute.local", everyone, "ChangeMe!123"));
        // The sender does not notify themself.
        Assert.False(await HasNotificationAsync("director@institute.local", everyone, "ChangeMe!123"));
    }

    [Theory]
    [InlineData("AllStaff", "staff@institute.local", "teacher@institute.local")]
    [InlineData("AllTeachers", "teacher@institute.local", "staff@institute.local")]
    public async Task Broadcast_to_one_role_reaches_only_that_role(string audience, string member, string other)
    {
        var f = await ArrangeAsync();
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var marker = Marker();

        var count = await GetDataAsync(director, $"/api/NotificationBroadcasts/audience-count?audience={audience}");
        Assert.True(count.GetProperty("recipientCount").GetInt32() >= 1);

        var res = await PostAsync(director, "/api/NotificationBroadcasts", new { audience, title = "عنوان", body = marker });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var sent = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(audience, sent.GetProperty("audience").GetString());
        Assert.Equal(count.GetProperty("recipientCount").GetInt32(), sent.GetProperty("recipientCount").GetInt32());

        Assert.True(await HasNotificationAsync(member, marker, "ChangeMe!123"));
        Assert.False(await HasNotificationAsync(other, marker, "ChangeMe!123"));
        Assert.False(await HasNotificationAsync("director@institute.local", marker, "ChangeMe!123"));
        Assert.False(await HasNotificationAsync(f.StudentA.Email, marker));
    }

    [Fact]
    public async Task A_staff_member_writing_to_all_staff_does_not_notify_themself()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var colleague = $"col{Guid.NewGuid():N}"[..12] + "@institute.local";
        (await PostAsync(director, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email = colleague,
    firstName = "Colleague",
    lastName = "Fixture",
    password = Password,
    role = "Staff",
    phone = "+12025550123",
    phoneCountryCode = "IR"
})).EnsureSuccessStatusCode();
        var staff = await LoginAsync("staff@institute.local", "ChangeMe!123");
        var marker = Marker();

        var seenByDirector = (await GetDataAsync(director, "/api/NotificationBroadcasts/audience-count?audience=AllStaff")).GetProperty("recipientCount").GetInt32();
        var seenBySender = (await GetDataAsync(staff, "/api/NotificationBroadcasts/audience-count?audience=AllStaff")).GetProperty("recipientCount").GetInt32();
        Assert.Equal(seenByDirector - 1, seenBySender);

        (await PostAsync(staff, "/api/NotificationBroadcasts", new { audience = "AllStaff", body = marker })).EnsureSuccessStatusCode();

        Assert.True(await HasNotificationAsync(colleague, marker));
        Assert.False(await HasNotificationAsync("staff@institute.local", marker, "ChangeMe!123"));
    }

    [Fact]
    public async Task Broadcast_shows_in_the_recipient_news_and_in_staff_history()
    {
        var f = await ArrangeAsync();
        var staffToken = await LoginAsync("director@institute.local", "ChangeMe!123");
        var marker = Marker();
        (await PostAsync(staffToken, "/api/NotificationBroadcasts", new { audience = "Class", targetId = f.ClassA, body = marker })).EnsureSuccessStatusCode();

        var mine = await GetDataAsync(await LoginAsync(f.StudentA.Email, Password), "/api/Announcements/mine");
        Assert.Contains(mine.EnumerateArray(), x => x.GetProperty("body").GetString() == marker);
        var other = await GetDataAsync(await LoginAsync(f.StudentB.Email, Password), "/api/Announcements/mine");
        Assert.DoesNotContain(other.EnumerateArray(), x => x.GetProperty("body").GetString() == marker);

        var history = await GetDataAsync(staffToken, "/api/NotificationBroadcasts");
        var row = history.EnumerateArray().Single(x => x.GetProperty("body").GetString() == marker);
        Assert.Equal("اعلان", row.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("targetName").GetString()));
    }

    [Fact]
    public async Task Students_and_teachers_cannot_broadcast()
    {
        var f = await ArrangeAsync();
        foreach (var token in new[]
        {
            await LoginAsync(f.StudentA.Email, Password),
            await LoginAsync("teacher@institute.local", "ChangeMe!123")
        })
        {
            var res = await PostAsync(token, "/api/NotificationBroadcasts", new { audience = "AllUsers", body = "no" });
            Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
            using var get = new HttpRequestMessage(HttpMethod.Get, "/api/NotificationBroadcasts");
            get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(get)).StatusCode);
        }
    }

    [Theory]
    [InlineData("Nobody", null)]
    [InlineData("99", null)]
    [InlineData("Class", null)]
    [InlineData("Course", 999999)]
    public async Task Broadcast_rejects_a_bad_audience_or_target(string audience, int? targetId)
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var res = await PostAsync(director, "/api/NotificationBroadcasts", new { audience, targetId, body = "x" });
        Assert.NotEqual(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Broadcast_to_an_empty_class_is_refused()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = (await GetDataAsync(director, "/api/Users?role=Teacher"))[0].GetProperty("id").GetInt32();
        var empty = await CreateClassAsync(director, teacherId, null);
        var res = await PostAsync(director, "/api/NotificationBroadcasts", new { audience = "Class", targetId = empty, body = "x" });
        Assert.NotEqual(HttpStatusCode.OK, res.StatusCode);
    }

    private sealed record Fixture(int CatalogCourseId, int CourseId, int ClassA, (int Id, string Email) StudentA, (int Id, string Email) StudentB, (int Id, string Email) Outsider);

    /// <summary>A program with one course and two classes; one student in each class and one in no class.</summary>
    private async Task<Fixture> ArrangeAsync()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = (await GetDataAsync(director, "/api/Users?role=Teacher"))[0].GetProperty("id").GetInt32();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var program = await PostAsync(director, "/api/Courses", new { name = $"Prog {suffix}", code = $"P{suffix}" });
        program.EnsureSuccessStatusCode();
        var catalogCourseId = Id(await program.Content.ReadAsStringAsync());
        var course = await PostAsync(director, "/api/Courses", new { code = Guid.NewGuid().ToString("N"),   name = $"Course {suffix}"});
        course.EnsureSuccessStatusCode();
        var courseId = Id(await course.Content.ReadAsStringAsync());

        var classA = await CreateClassAsync(director, teacherId, courseId);
        var classB = await CreateClassAsync(director, teacherId, courseId);
        var studentA = await CreateStudentAsync(director);
        var studentB = await CreateStudentAsync(director);
        var outsider = await CreateStudentAsync(director);
        (await PostAsync(director, $"/api/Classes/{classA}/enroll", new { studentUserId = studentA.Id })).EnsureSuccessStatusCode();
        (await PostAsync(director, $"/api/Classes/{classB}/enroll", new { studentUserId = studentB.Id })).EnsureSuccessStatusCode();
        return new Fixture(courseId, courseId, classA, studentA, studentB, outsider);
    }

    private static string Marker() => $"m{Guid.NewGuid():N}";

    private static int Id(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("data").GetProperty("id").GetInt32();

    private async Task<int> CreateClassAsync(string token, int teacherUserId, int? courseId, int? catalogCourseId = null)
    {
        var termId = (await GetDataAsync(token, "/api/Terms"))[0].GetProperty("id").GetInt32();
        var title = $"Aud {Guid.NewGuid():N}"[..14];
        var res = catalogCourseId is int directCourseId
            ? await PostAsync(token, "/api/Classes", new { title, level = "B1", termId, teacherUserId, capacity = 10, courseId = directCourseId, plannedSessionCount = 12, sessionDurationMinutes = 90 })
            : courseId is null
            ? await PostAsync(token, "/api/Classes", new {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,  title, level = "B1", termId, teacherUserId, capacity = 10 })
            : await PostAsync(token, "/api/Classes", new { courseId = courseId, level = "B1", plannedSessionCount = 12, sessionDurationMinutes = 60,  termId, teacherUserId, title, capacity = 10 });
        res.EnsureSuccessStatusCode();
        return Id(await res.Content.ReadAsStringAsync());
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        var res = await PostAsync(token, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Audience",
    lastName = "Student",
    password = Password,
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        res.EnsureSuccessStatusCode();
        return (Id(await res.Content.ReadAsStringAsync()), email);
    }

    private async Task<List<JsonElement>> NotificationsAsync(string email, string password = Password)
    {
        var data = await GetDataAsync(await LoginAsync(email, password), "/api/Notifications/mine");
        return data.GetProperty("items").EnumerateArray().ToList();
    }

    private async Task<bool> HasNotificationAsync(string email, string marker, string password = Password) =>
        (await NotificationsAsync(email, password)).Any(n => n.GetProperty("body").GetString()!.Contains(marker));

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetDataAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
    }

    private async Task<HttpResponseMessage> PostAsync(string token, string url, object body)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }
}
