using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Api;
using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class NotificationPreferenceTests : IClassFixture<WebPushApiFactory>
{
    private const string Admin = "ChangeMe!123";
    private const string StudentPassword = "Student#12345";
    private readonly WebPushApiFactory _factory;
    private readonly HttpClient _client;

    public NotificationPreferenceTests(WebPushApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ─── Categories ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(InAppNotification.TemplateClassAnnouncement, NotificationCategory.Classes)]
    [InlineData(InAppNotification.TemplateSessionStartingSoon, NotificationCategory.Classes)]
    [InlineData(InAppNotification.TemplateAttendanceAbsent, NotificationCategory.Classes)]
    [InlineData(InAppNotification.TemplateAssignmentCreated, NotificationCategory.Homework)]
    [InlineData(InAppNotification.TemplateQuizPublished, NotificationCategory.Homework)]
    [InlineData(InAppNotification.TemplateCertificateIssued, NotificationCategory.Homework)]
    [InlineData(InAppNotification.TemplateInvoiceOverdue, NotificationCategory.Billing)]
    [InlineData(InAppNotification.TemplatePaymentReceipt, NotificationCategory.Billing)]
    [InlineData(InAppNotification.TemplateEnrollmentStatus, NotificationCategory.Enrollment)]
    [InlineData(InAppNotification.TemplateWaitlistAccepted, NotificationCategory.Enrollment)]
    [InlineData(InAppNotification.TemplatePlacementRequested, NotificationCategory.Admin)]
    [InlineData(InAppNotification.TemplateContactRequested, NotificationCategory.Admin)]
    [InlineData(InAppNotification.TemplateReviewSubmitted, NotificationCategory.Admin)]
    [InlineData(InAppNotification.TemplateDailyDigest, NotificationCategory.Admin)]
    public void A_template_belongs_to_the_category_of_its_first_segment(string template, NotificationCategory expected) =>
        Assert.Equal(expected, NotificationCategories.Of(template));

    [Fact]
    public void Every_template_has_a_category_except_the_institutes_own_messages()
    {
        var withoutCategory = typeof(InAppNotification)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.Name.StartsWith("Template") && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(key => NotificationCategories.Of(key) is null);

        Assert.Equal([InAppNotification.TemplateBroadcast], withoutCategory);
    }

    [Fact]
    public void An_unknown_group_has_no_switch_so_it_can_not_go_silent() =>
        Assert.Null(NotificationCategories.Of("something.new"));

    // ─── Reading and saving ─────────────────────────────────────────────────

    [Fact]
    public async Task Preferences_are_for_signed_in_users_only()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/Notifications/preferences")).StatusCode);
        var res = await _client.PutAsJsonAsync("/api/Notifications/preferences", new { category = "Billing", pushEnabled = false });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Everything_starts_on_and_only_office_roles_see_the_admin_switch()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var student = await LoginAsync((await CreateStudentAsync(director)).Email, StudentPassword);

        var mine = await PreferencesAsync(student);
        Assert.Equal(["Classes", "Homework", "Billing", "Enrollment"], mine.Keys);
        Assert.All(mine.Values, Assert.True);

        Assert.Contains("Admin", (await PreferencesAsync(director)).Keys);
        Assert.Contains("Admin", (await PreferencesAsync(await LoginAsync("staff@institute.local", Admin))).Keys);
        Assert.DoesNotContain("Admin", (await PreferencesAsync(await LoginAsync("teacher@institute.local", Admin))).Keys);
    }

    [Fact]
    public async Task A_choice_is_saved_for_that_user_and_that_category_only()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var one = await LoginAsync((await CreateStudentAsync(director)).Email, StudentPassword);
        var other = await LoginAsync((await CreateStudentAsync(director)).Email, StudentPassword);

        var answer = await SetAsync(one, "Billing", false);
        answer.EnsureSuccessStatusCode();
        var returned = JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Contains(returned.EnumerateArray(), p => p.GetProperty("category").GetString() == "Billing" && !p.GetProperty("pushEnabled").GetBoolean());

        var saved = await PreferencesAsync(one);
        Assert.False(saved["Billing"]);
        Assert.True(saved["Homework"]);
        Assert.True((await PreferencesAsync(other))["Billing"]);

        // Saving again updates the same row instead of breaking the unique index.
        (await SetAsync(one, "Billing", true)).EnsureSuccessStatusCode();
        (await SetAsync(one, "Billing", false)).EnsureSuccessStatusCode();
        Assert.False((await PreferencesAsync(one))["Billing"]);
    }

    [Theory]
    [InlineData("Nope")]
    [InlineData("7")]
    [InlineData("")]
    [InlineData("Admin")]
    public async Task A_student_can_not_save_a_category_they_do_not_have(string category)
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var student = await LoginAsync((await CreateStudentAsync(director)).Email, StudentPassword);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(student, category, false)).StatusCode);
    }

    // ─── The promise: no push, but still in the bell ────────────────────────

    [Fact]
    public async Task A_muted_category_stays_in_the_bell_and_stays_off_the_device()
    {
        var f = await ArrangeClassAsync();
        var mutedDevice = await SubscribeAsync(f.Student.Token);
        var otherDevice = await SubscribeAsync(f.Classmate.Token);
        (await SetAsync(f.Student.Token, "Homework", false)).EnsureSuccessStatusCode();
        DrainQueue();

        var assignmentId = await CreateAssignmentAsync(f);

        var message = Assert.Single(DrainQueue(), m => m.Tag == $"assignment.created-{assignmentId}");
        Assert.Contains(f.Student.Id, message.UserIds);
        Assert.Equal([f.Student.Id], message.PushMutedUserIds);

        var hub = new RecordingHubContext();
        await DeliverAsync(message, hub);

        Assert.DoesNotContain(_factory.Push.Sent, s => s.Target.Endpoint == mutedDevice);
        Assert.Single(_factory.Push.Sent, s => s.Target.Endpoint == otherDevice);

        // The open page still hears about it, so the bell updates without a reload.
        Assert.Contains(f.Student.Id.ToString(), hub.ToUsers);
        Assert.Contains(f.Classmate.Id.ToString(), hub.ToUsers);

        var mine = await GetDataAsync(f.Student.Token, "/api/Notifications/mine");
        var row = Assert.Single(mine.GetProperty("items").EnumerateArray(), n =>
            n.GetProperty("templateKey").GetString() == InAppNotification.TemplateAssignmentCreated
            && n.GetProperty("relatedEntityId").GetInt32() == assignmentId);
        Assert.False(row.GetProperty("isRead").GetBoolean());
    }

    [Fact]
    public async Task Turning_a_category_back_on_brings_the_push_back()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        (await SetAsync(f.Student.Token, "Homework", false)).EnsureSuccessStatusCode();
        (await SetAsync(f.Student.Token, "Homework", true)).EnsureSuccessStatusCode();
        DrainQueue();

        var assignmentId = await CreateAssignmentAsync(f);

        var message = Assert.Single(DrainQueue(), m => m.Tag == $"assignment.created-{assignmentId}");
        Assert.Empty(message.PushMutedUserIds!);
        await DeliverAsync(message);
        Assert.Single(_factory.Push.Sent, s => s.Target.Endpoint == device);
    }

    [Fact]
    public async Task Muting_one_category_leaves_the_others_alone()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        (await SetAsync(f.Student.Token, "Billing", false)).EnsureSuccessStatusCode();
        DrainQueue();

        var assignmentId = await CreateAssignmentAsync(f);

        await DeliverAsync(Assert.Single(DrainQueue(), m => m.Tag == $"assignment.created-{assignmentId}"));
        Assert.Single(_factory.Push.Sent, s => s.Target.Endpoint == device);
    }

    [Fact]
    public async Task A_class_starting_or_cancelled_reaches_the_device_even_when_classes_are_muted()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        (await SetAsync(f.Student.Token, "Classes", false)).EnsureSuccessStatusCode();
        var occurrences = await TestOccurrenceHelper.CreateOccurrenceBatchAsync(_client, f.TeacherToken, f.ClassId, 2);
        DrainQueue();

        var sessionId = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(_client, f.TeacherToken, f.ClassId, occurrences[0]);
        var live = Assert.Single(DrainQueue(), m => m.Tag == $"session.live-{sessionId}");
        Assert.DoesNotContain(f.Student.Id, live.PushMutedUserIds ?? []);
        await DeliverAsync(live);
        Assert.Contains(_factory.Push.Sent, s => s.Target.Endpoint == device && s.Payload.Contains($"session.live-{sessionId}"));

        (await PostAsync(f.TeacherToken, $"/api/Occurrences/{occurrences[1]}/cancel", new { })).EnsureSuccessStatusCode();
        var cancelled = Assert.Single(DrainQueue(), m => m.Tag == $"session.cancelled-{occurrences[1]}");
        await DeliverAsync(cancelled);
        Assert.Contains(_factory.Push.Sent, s => s.Target.Endpoint == device && s.Payload.Contains($"session.cancelled-{occurrences[1]}"));
    }

    [Fact]
    public async Task A_class_announcement_respects_the_classes_switch()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        (await SetAsync(f.Student.Token, "Classes", false)).EnsureSuccessStatusCode();
        DrainQueue();

        (await PostAsync(f.TeacherToken, "/api/Announcements", new { classId = f.ClassId, body = "فردا کلاس نداریم." })).EnsureSuccessStatusCode();

        var message = Assert.Single(DrainQueue(), m => m.Tag.StartsWith("announcement-") && m.UserIds.Contains(f.Student.Id));
        Assert.Contains(f.Student.Id, message.PushMutedUserIds!);
        await DeliverAsync(message);
        Assert.DoesNotContain(_factory.Push.Sent, s => s.Target.Endpoint == device);
        Assert.True(await RowExistsAsync(f.Student.Id, InAppNotification.TemplateClassAnnouncement));
    }

    [Fact]
    public async Task A_start_reminder_respects_the_classes_switch()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        (await SetAsync(f.Student.Token, "Classes", false)).EnsureSuccessStatusCode();

        var now = new DateTime(2033, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.ClassSessionOccurrences.Add(ClassSessionOccurrence.Create(f.ClassId, now.AddMinutes(10), now.AddMinutes(70), 971));
            await db.SaveChangesAsync();
        }
        DrainQueue();

        using (var scope = _factory.Services.CreateScope())
        {
            await SessionStartReminder.SendDueAsync(
                scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
                scope.ServiceProvider.GetRequiredService<INotificationQueue>(),
                now,
                15,
                CancellationToken.None);
        }

        var message = Assert.Single(DrainQueue(), m => m.UserIds.Contains(f.Student.Id));
        Assert.Contains(f.Student.Id, message.PushMutedUserIds!);
        await DeliverAsync(message);
        Assert.DoesNotContain(_factory.Push.Sent, s => s.Target.Endpoint == device);
        Assert.True(await RowExistsAsync(f.Student.Id, InAppNotification.TemplateSessionStartingSoon));
    }

    [Fact]
    public async Task A_changed_grade_updates_the_bell_row_without_a_push_when_muted()
    {
        var f = await ArrangeClassAsync();
        (await SetAsync(f.Student.Token, "Homework", false)).EnsureSuccessStatusCode();
        using var scope = _factory.Services.CreateScope();
        var notifier = scope.ServiceProvider.GetRequiredService<UserNotifier>();
        DrainQueue();

        await notifier.SendAsync([f.Student.Id], new NotificationDraft(
            InAppNotification.TemplateAssignmentGraded, "نمره", "۱۰", InAppNotification.EntityAssignmentSubmission, 987_001, "/dashboard/homework", Repeat: true));
        await notifier.SendAsync([f.Student.Id], new NotificationDraft(
            InAppNotification.TemplateAssignmentGraded, "نمره", "۱۸", InAppNotification.EntityAssignmentSubmission, 987_001, "/dashboard/homework", Repeat: true));

        var messages = DrainQueue();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, m => Assert.Contains(f.Student.Id, m.PushMutedUserIds!));

        using var check = _factory.Services.CreateScope();
        var row = await check.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications
            .SingleAsync(n => n.UserId == f.Student.Id && n.RelatedEntityId == 987_001);
        Assert.Equal("۱۸", row.Body);
        Assert.False(row.IsRead);
    }

    [Fact]
    public async Task A_message_from_the_institute_has_no_switch()
    {
        var f = await ArrangeClassAsync();
        var device = await SubscribeAsync(f.Student.Token);
        foreach (var category in new[] { "Classes", "Homework", "Billing", "Enrollment" })
            (await SetAsync(f.Student.Token, category, false)).EnsureSuccessStatusCode();
        DrainQueue();

        var director = await LoginAsync("director@institute.local", Admin);
        (await PostAsync(director, "/api/NotificationBroadcasts", new { audience = "Class", targetId = f.ClassId, title = "تعطیلی", body = "فردا آموزشگاه تعطیل است." })).EnsureSuccessStatusCode();

        await DeliverAsync(Assert.Single(DrainQueue(), m => m.Tag.StartsWith("broadcast-")));
        Assert.Single(_factory.Push.Sent, s => s.Target.Endpoint == device);
    }

    // ─── Arrange ────────────────────────────────────────────────────────────

    private sealed record Person(int Id, string Email, string Token);

    private sealed record Arranged(int ClassId, string TeacherToken, Person Student, Person Classmate);

    private async Task<Arranged> ArrangeClassAsync()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var teacher = await LoginAsync("teacher@institute.local", Admin);
        var teacherId = (await GetDataAsync(director, "/api/Users?role=Teacher"))[0].GetProperty("id").GetInt32();
        var termId = (await GetDataAsync(director, "/api/Terms"))[0].GetProperty("id").GetInt32();
        var created = await PostAsync(director, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, director), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"Prefs {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId = teacherId,
            capacity = 10
        });
        created.EnsureSuccessStatusCode();
        var classId = IdOf(await created.Content.ReadAsStringAsync());

        var student = await EnrolledStudentAsync(director, classId);
        var classmate = await EnrolledStudentAsync(director, classId);
        return new Arranged(classId, teacher, student, classmate);
    }

    private async Task<Person> EnrolledStudentAsync(string director, int classId)
    {
        var (id, email) = await CreateStudentAsync(director);
        (await PostAsync(director, $"/api/Classes/{classId}/enroll", new { studentUserId = id })).EnsureSuccessStatusCode();
        return new Person(id, email, await LoginAsync(email, StudentPassword));
    }

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"pref{Guid.NewGuid():N}"[..12] + "@institute.local";
        var res = await PostAsync(token, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Prefs",
    lastName = "Student",
    password = StudentPassword,
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        res.EnsureSuccessStatusCode();
        return (IdOf(await res.Content.ReadAsStringAsync()), email);
    }

    private async Task<int> CreateAssignmentAsync(Arranged f)
    {
        var res = await PostAsync(f.TeacherToken, "/api/Assignments", new
        {
            classId = f.ClassId,
            title = "Essay",
            instructions = "x",
            dueAtUtc = DateTime.UtcNow.AddDays(3),
            maxScore = 20,
            submissionType = 1,
            allowLate = false
        });
        res.EnsureSuccessStatusCode();
        return IdOf(await res.Content.ReadAsStringAsync());
    }

    private async Task<string> SubscribeAsync(string token)
    {
        var endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";
        (await PostAsync(token, "/api/PushSubscriptions", new { endpoint, p256dh = "p256", auth = "secret" })).EnsureSuccessStatusCode();
        return endpoint;
    }

    private async Task<Dictionary<string, bool>> PreferencesAsync(string token) =>
        (await GetDataAsync(token, "/api/Notifications/preferences")).EnumerateArray()
            .ToDictionary(p => p.GetProperty("category").GetString()!, p => p.GetProperty("pushEnabled").GetBoolean());

    private async Task<HttpResponseMessage> SetAsync(string token, string category, bool pushEnabled)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, "/api/Notifications/preferences")
        {
            Content = JsonContent.Create(new { category, pushEnabled })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task DeliverAsync(UserNotificationMessage message, IHubContext<NotificationsHub>? hub = null)
    {
        using var scope = _factory.Services.CreateScope();
        await NotificationDelivery.DeliverAsync(
            message,
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<IPushSender>(),
            hub ?? scope.ServiceProvider.GetRequiredService<IHubContext<NotificationsHub>>(),
            4,
            CancellationToken.None);
    }

    private List<UserNotificationMessage> DrainQueue()
    {
        var reader = _factory.Services.GetRequiredService<NotificationQueue>().Reader;
        var messages = new List<UserNotificationMessage>();
        while (reader.TryRead(out var message))
            messages.Add(message);
        return messages;
    }

    private async Task<bool> RowExistsAsync(int userId, string template)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications
            .AnyAsync(n => n.UserId == userId && n.TemplateKey == template);
    }

    private static int IdOf(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("data").GetProperty("id").GetInt32();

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

    /// <summary>Remembers who the open-page message was addressed to.</summary>
    private sealed class RecordingHubContext : IHubContext<NotificationsHub>, IHubClients, IClientProxy
    {
        public List<string> ToUsers { get; } = [];

        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds)
        {
            ToUsers.AddRange(userIds);
            return this;
        }

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public IClientProxy All => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
        public IClientProxy Group(string groupName) => throw new NotSupportedException();
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
        public IClientProxy User(string userId) => throw new NotSupportedException();
    }
}
