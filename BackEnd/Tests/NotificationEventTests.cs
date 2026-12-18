using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class NotificationEventTests : IClassFixture<WebPushApiFactory>
{
    private const string Admin = "ChangeMe!123";
    private const string StudentPassword = "Student#12345";
    private readonly WebPushApiFactory _factory;
    private readonly HttpClient _client;

    public NotificationEventTests(WebPushApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Placement_test_of_a_student_without_a_class_reaches_staff_only()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var student = await CreateStudentAsync(director);
        DrainQueue();

        var attemptId = await FinishPlacementTestAsync(await LoginAsync(student.Email, StudentPassword));

        var staffId = await UserIdAsync("staff@institute.local");
        var directorId = await UserIdAsync("director@institute.local");
        var row = await SingleRowAsync(staffId, InAppNotification.TemplatePlacementFinished, attemptId);
        Assert.Contains(student.Name, row.Body);
        Assert.Contains("سطح پیشنهادی", row.Body);
        Assert.Equal(0, await RowCountAsync(directorId, InAppNotification.TemplatePlacementFinished, attemptId));

        var message = Assert.Single(DrainQueue(), m => m.Tag.StartsWith("placement.finished"));
        Assert.Equal("/dashboard/placement/admit", message.Url);
        Assert.Contains(staffId, message.UserIds);
    }

    [Fact]
    public async Task Placement_test_of_a_student_already_in_a_class_tells_nobody()
    {
        var f = await ArrangeClassAsync();
        var attemptId = await FinishPlacementTestAsync(await LoginAsync(f.Student.Email, StudentPassword));
        var staffId = await UserIdAsync("staff@institute.local");
        Assert.Equal(0, await RowCountAsync(staffId, InAppNotification.TemplatePlacementFinished, attemptId));
    }

    [Fact]
    public async Task Feedback_tells_only_the_director_and_leaves_no_trace_of_the_message()
    {
        var text = "متن ناشناس آزمون " + Guid.NewGuid();
        DrainQueue();

        (await _client.PostAsJsonAsync("/api/SiteFeedback", new { message = text })).EnsureSuccessStatusCode();

        var directorId = await UserIdAsync("director@institute.local");
        var day = UserNotifier.DayKey(DateTime.UtcNow);
        var row = await SingleRowAsync(directorId, InAppNotification.TemplateFeedbackSubmitted, day);
        Assert.Equal(InAppNotification.EntityDay, row.RelatedEntityType);
        Assert.DoesNotContain(text, row.Body);
        Assert.DoesNotContain(text, row.PayloadJson);
        Assert.Equal(0, await RowCountAsync(await UserIdAsync("staff@institute.local"), InAppNotification.TemplateFeedbackSubmitted, day));
        Assert.Equal(0, await RowCountAsync(await UserIdAsync("teacher@institute.local"), InAppNotification.TemplateFeedbackSubmitted, day));

        var message = Assert.Single(DrainQueue(), m => m.Tag.StartsWith("feedback.submitted"));
        Assert.Equal("/dashboard/feedback", message.Url);
        Assert.Contains(directorId, message.UserIds);
        Assert.DoesNotContain(text, message.Body);
    }

    [Fact]
    public async Task A_second_feedback_the_same_day_brings_the_one_row_back_as_unread()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        (await _client.PostAsJsonAsync("/api/SiteFeedback", new { message = "پیام نخست آزمون" })).EnsureSuccessStatusCode();
        (await PostAsync(director, "/api/Notifications/read-all", new { })).EnsureSuccessStatusCode();
        DrainQueue();

        (await _client.PostAsJsonAsync("/api/SiteFeedback", new { message = "پیام دوم آزمون" })).EnsureSuccessStatusCode();

        var row = await SingleRowAsync(await UserIdAsync("director@institute.local"), InAppNotification.TemplateFeedbackSubmitted, UserNotifier.DayKey(DateTime.UtcNow));
        Assert.False(row.IsRead);
        Assert.Single(DrainQueue(), m => m.Tag.StartsWith("feedback.submitted"));
    }

    [Fact]
    public async Task Feedback_caught_by_the_honeypot_tells_nobody()
    {
        DrainQueue();
        (await _client.PostAsJsonAsync("/api/SiteFeedback", new { message = "تبلیغ ربات", website = "http://spam.example" })).EnsureSuccessStatusCode();
        Assert.DoesNotContain(DrainQueue(), m => m.Tag.StartsWith("feedback.submitted"));
    }

    [Fact]
    public async Task A_student_signing_up_on_the_site_reaches_reception()
    {
        var email = $"reg{Guid.NewGuid():N}"[..12] + "@institute.local";
        var name = $"Newcomer {Guid.NewGuid():N}"[..16];
        DrainQueue();

        var res = await _client.PostAsJsonAsync("/api/Identity/register", new
{
    email,
    password = StudentPassword,
    firstName = (name).Split(' ', 2)[0],
    lastName = (name).Contains(' ') ? (name)[((name).IndexOf(' ') + 1)..] : "Fixture",
    isForeignNational = true,
    username = $"public.{Guid.NewGuid():N}",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        res.EnsureSuccessStatusCode();

        var staffId = await UserIdAsync("staff@institute.local");
        var row = await SingleRowAsync(staffId, InAppNotification.TemplateStudentRegistered, await UserIdAsync(email));
        Assert.Contains(name, row.Body);
        var message = Assert.Single(DrainQueue(), m => m.Tag.StartsWith("student.registered"));
        Assert.Equal("/dashboard/users", message.Url);
        Assert.Contains(staffId, message.UserIds);
    }

    [Fact]
    public async Task An_account_staff_created_is_no_news_to_reception()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var student = await CreateStudentAsync(director);
        Assert.Equal(0, await RowCountAsync(await UserIdAsync("staff@institute.local"), InAppNotification.TemplateStudentRegistered, student.Id));
    }

    [Fact]
    public async Task Payment_tells_the_director_who_paid_what_for_which_class_and_course()
    {
        var f = await ArrangeClassAsync();
        var staff = await LoginAsync("staff@institute.local", Admin);
        var director = await LoginAsync("director@institute.local", Admin);
        var invoiceId = await IssueInvoiceAsync(director, f, 750_000);

        var paid = await PostAsync(staff, $"/api/Invoices/{invoiceId}/payments", new { amount = 500_000, method = "Transfer", referenceCode = "R-9" });
        paid.EnsureSuccessStatusCode();
        var paymentId = JsonDocument.Parse(await paid.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("payments")[0].GetProperty("id").GetInt32();

        var directorId = await UserIdAsync("director@institute.local");
        var row = await SingleRowAsync(directorId, InAppNotification.TemplatePaymentRecorded, paymentId);
        Assert.Contains("۵۰۰٬۰۰۰ ریال", row.Body);
        Assert.Contains(f.Student.Name, row.Body);
        Assert.Contains(f.ClassTitle, row.Body);
        Assert.Contains(f.CourseName, row.Body);
        Assert.Contains("واریز بانکی", row.Body);
        Assert.Contains("R-9", row.Body);

        var receipt = await SingleRowAsync(f.Student.Id, InAppNotification.TemplatePaymentReceipt, paymentId);
        Assert.Contains("مانده", receipt.Body);
        Assert.Contains("۲۵۰٬۰۰۰", receipt.Body);

        var staffId = await UserIdAsync("staff@institute.local");
        Assert.Equal(0, await RowCountAsync(staffId, InAppNotification.TemplatePaymentRecorded, paymentId));
    }

    [Fact]
    public async Task A_director_recording_a_payment_is_not_told_about_their_own_entry()
    {
        var f = await ArrangeClassAsync();
        var director = await LoginAsync("director@institute.local", Admin);
        var invoiceId = await IssueInvoiceAsync(director, f, 100_000);

        var paid = await PostAsync(director, $"/api/Invoices/{invoiceId}/payments", new { amount = 100_000, method = "Cash" });
        paid.EnsureSuccessStatusCode();
        var paymentId = JsonDocument.Parse(await paid.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("payments")[0].GetProperty("id").GetInt32();

        var directorId = await UserIdAsync("director@institute.local");
        Assert.Equal(0, await RowCountAsync(directorId, InAppNotification.TemplatePaymentRecorded, paymentId));
        Assert.Contains("تسویه", (await SingleRowAsync(f.Student.Id, InAppNotification.TemplatePaymentReceipt, paymentId)).Body);
    }

    [Fact]
    public async Task Homework_flow_notifies_students_then_teacher_then_student_again()
    {
        var f = await ArrangeClassAsync();
        var director = await LoginAsync("director@institute.local", Admin);
        var outsider = await CreateStudentAsync(director);
        var teacher = await LoginAsync("teacher@institute.local", Admin);

        var created = await PostAsync(teacher, "/api/Assignments", new
        {
            classId = f.ClassId,
            title = "Essay",
            instructions = "x",
            dueAtUtc = DateTime.UtcNow.AddDays(3),
            maxScore = 20,
            submissionType = 1,
            allowLate = false
        });
        created.EnsureSuccessStatusCode();
        var assignmentId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        await SingleRowAsync(f.Student.Id, InAppNotification.TemplateAssignmentCreated, assignmentId);
        Assert.Equal(0, await RowCountAsync(outsider.Id, InAppNotification.TemplateAssignmentCreated, assignmentId));

        var studentToken = await LoginAsync(f.Student.Email, StudentPassword);
        var submitted = await PostAsync(studentToken, $"/api/Assignments/{assignmentId}/submission/submit", new { bodyText = "Done." });
        submitted.EnsureSuccessStatusCode();
        var submissionId = JsonDocument.Parse(await submitted.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var told = await SingleRowAsync(f.TeacherId, InAppNotification.TemplateAssignmentSubmitted, submissionId);
        Assert.Contains(f.Student.Name, told.Body);
        Assert.Contains($"/assignments/{assignmentId}/grade", told.PayloadJson);

        (await PostAsync(teacher, $"/api/Assignments/{assignmentId}/submissions/{submissionId}/grade", new { score = 18, feedback = "ok" })).EnsureSuccessStatusCode();
        var grade = await SingleRowAsync(f.Student.Id, InAppNotification.TemplateAssignmentGraded, submissionId);
        Assert.Contains("نمره ۱۸ از ۲۰", grade.Body);
    }

    [Fact]
    public async Task Opening_the_room_sends_students_straight_to_the_class_and_cancelling_is_urgent()
    {
        var f = await ArrangeClassAsync();
        var teacher = await LoginAsync("teacher@institute.local", Admin);
        var occurrences = await TestOccurrenceHelper.CreateOccurrenceBatchAsync(_client, teacher, f.ClassId, 2);
        DrainQueue();

        var sessionId = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(_client, teacher, f.ClassId, occurrences[0]);
        var live = Assert.Single(DrainQueue(), m => m.Tag == $"session.live-{sessionId}");
        Assert.Contains(f.Student.Id, live.UserIds);
        Assert.Equal($"/classroom/{sessionId}", live.Url);
        Assert.True(live.Urgent);
        Assert.Equal("ورود به کلاس", live.ActionLabel);

        (await PostAsync(teacher, $"/api/Occurrences/{occurrences[1]}/cancel", new { })).EnsureSuccessStatusCode();
        var cancelled = Assert.Single(DrainQueue(), m => m.Tag == $"session.cancelled-{occurrences[1]}");
        Assert.Contains(f.Student.Id, cancelled.UserIds);
        Assert.DoesNotContain(f.TeacherId, cancelled.UserIds);
        Assert.True(cancelled.Urgent);
    }

    [Fact]
    public async Task Enrollment_tells_the_student_and_the_teacher()
    {
        var f = await ArrangeClassAsync();
        await SingleRowAsync(f.Student.Id, InAppNotification.TemplateEnrollmentStatus, f.EnrollmentId);
        var joined = await SingleRowAsync(f.TeacherId, InAppNotification.TemplateStudentJoined, f.EnrollmentId);
        Assert.Contains(f.Student.Name, joined.Body);
    }

    [Fact]
    public async Task Tapping_a_device_notification_marks_only_that_users_rows_read()
    {
        var f = await ArrangeClassAsync();
        var token = await LoginAsync(f.Student.Email, StudentPassword);

        var res = await PostAsync(token, "/api/Notifications/read-related", new
        {
            relatedEntityType = InAppNotification.EntityClassEnrollment,
            relatedEntityId = f.EnrollmentId
        });
        res.EnsureSuccessStatusCode();
        Assert.Equal(0, JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("unreadCount").GetInt32());

        using var scope = _factory.Services.CreateScope();
        var rows = scope.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications;
        Assert.False(await rows.AnyAsync(n => n.UserId == f.Student.Id && n.RelatedEntityId == f.EnrollmentId && n.ReadAt == null));
        Assert.True(await rows.AnyAsync(n => n.UserId == f.TeacherId && n.RelatedEntityId == f.EnrollmentId && n.ReadAt == null));
    }

    [Fact]
    public async Task Due_soon_reminder_waits_for_waking_hours_and_goes_out_once()
    {
        var f = await ArrangeClassAsync();
        var quiet = new DateTime(2031, 3, 1, 0, 0, 0, DateTimeKind.Utc); // 03:30 in Tehran
        var waking = new DateTime(2031, 3, 1, 6, 30, 0, DateTimeKind.Utc); // 10:00 in Tehran
        var teacher = await LoginAsync("teacher@institute.local", Admin);
        var created = await PostAsync(teacher, "/api/Assignments", new
        {
            classId = f.ClassId,
            title = "Due",
            instructions = "x",
            dueAtUtc = waking.AddHours(5),
            maxScore = 10,
            submissionType = 1,
            allowLate = false
        });
        created.EnsureSuccessStatusCode();
        var assignmentId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
        DrainQueue();

        await SweepAsync(quiet);
        Assert.Equal(0, await RowCountAsync(f.Student.Id, InAppNotification.TemplateAssignmentDueSoon, assignmentId));

        await SweepAsync(waking);
        await SweepAsync(waking.AddMinutes(5));
        await SingleRowAsync(f.Student.Id, InAppNotification.TemplateAssignmentDueSoon, assignmentId);
        Assert.Single(DrainQueue(), m => m.Tag == $"assignment.dueSoon-{assignmentId}");
    }

    [Fact]
    public async Task A_class_still_closed_ten_minutes_after_its_start_alerts_teacher_and_staff_even_at_night()
    {
        var f = await ArrangeClassAsync();
        var night = new DateTime(2031, 4, 1, 22, 0, 0, DateTimeKind.Utc); // 01:30 in Tehran
        int lateId;
        int earlyId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var late = ClassSessionOccurrence.Create(f.ClassId, night.AddMinutes(-12), night.AddMinutes(60), 951);
            var early = ClassSessionOccurrence.Create(f.ClassId, night.AddMinutes(-3), night.AddMinutes(60), 952);
            db.ClassSessionOccurrences.Add(late);
            db.ClassSessionOccurrences.Add(early);
            await db.SaveChangesAsync();
            lateId = late.Id;
            earlyId = early.Id;
        }

        await SweepAsync(night);

        await SingleRowAsync(f.TeacherId, InAppNotification.TemplateSessionNotStarted, lateId);
        await SingleRowAsync(await UserIdAsync("staff@institute.local"), InAppNotification.TemplateSessionNotStarted, lateId);
        Assert.Equal(0, await RowCountAsync(f.TeacherId, InAppNotification.TemplateSessionNotStarted, earlyId));
    }

    [Fact]
    public async Task Morning_digest_goes_to_staff_and_director_once_a_day()
    {
        var morning = new DateTime(2031, 5, 1, 6, 0, 0, DateTimeKind.Utc); // 09:30 in Tehran
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.PlacementRequests.Add(PlacementRequest.Create("نام", "خانوادگی", "09121234567", 25, "English", null, TeachingModes.Online, null, null, null));
            await db.SaveChangesAsync();
        }
        DrainQueue();

        await SweepAsync(morning);
        await SweepAsync(morning.AddHours(2));

        var key = UserNotifier.DayKey(morning);
        var staffRow = await SingleRowAsync(await UserIdAsync("staff@institute.local"), InAppNotification.TemplateDailyDigest, key);
        Assert.Contains("درخواست تعیین سطح", staffRow.Body);
        await SingleRowAsync(await UserIdAsync("director@institute.local"), InAppNotification.TemplateDailyDigest, key);
    }

    [Fact]
    public async Task A_notification_that_cannot_be_saved_does_not_break_the_request_behind_it()
    {
        var f = await ArrangeClassAsync();
        using var scope = _factory.Services.CreateScope();
        var notifier = scope.ServiceProvider.GetRequiredService<UserNotifier>();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // No such user: the foreign key rejects the row.
        await notifier.SendAsync([int.MaxValue], new NotificationDraft("test.broken", "t", "b", "Test", 1, "/dashboard"));

        // The same unit of work still saves, and the next notification still goes out.
        db.ClassSessionOccurrences.Add(ClassSessionOccurrence.Create(f.ClassId, new DateTime(2032, 1, 1, 10, 0, 0, DateTimeKind.Utc), new DateTime(2032, 1, 1, 11, 0, 0, DateTimeKind.Utc), 961));
        await db.SaveChangesAsync();
        await notifier.SendAsync([f.Student.Id], new NotificationDraft("test.after", "t", "b", "Test", 2, "/dashboard"));
        Assert.Equal(1, await RowCountAsync(f.Student.Id, "test.after", 2));
    }

    [Fact]
    public async Task Telling_again_updates_the_same_row_and_makes_it_unread()
    {
        var f = await ArrangeClassAsync();
        var token = await LoginAsync(f.Student.Email, StudentPassword);
        (await PostAsync(token, "/api/Notifications/read-all", new { })).EnsureSuccessStatusCode();

        var director = await LoginAsync("director@institute.local", Admin);
        (await PostAsync(director, $"/api/Classes/enrollments/{f.EnrollmentId}/suspend", new { })).EnsureSuccessStatusCode();

        var row = await SingleRowAsync(f.Student.Id, InAppNotification.TemplateEnrollmentStatus, f.EnrollmentId);
        Assert.Equal("ثبت‌نام شما معلق شد", row.Title);
        Assert.False(row.IsRead);
    }

    [Fact]
    public void Amounts_and_dates_read_in_persian()
    {
        Assert.Equal("۱٬۲۵۰٬۰۰۰ ریال", NotificationText.Money(1_250_000, "IRR"));
        Assert.Equal("۹۰٬۰۰۰ تومان", NotificationText.Money(90_000, "IRT"));
        // 2026-11-07 14:30 UTC is 16 Aban 1405, 18:00 in Tehran.
        Assert.Equal("۱۶ آبان ساعت ۱۸:۰۰", NotificationText.When(new DateTime(2026, 11, 7, 14, 30, 0, DateTimeKind.Utc)));
    }

    private sealed record Arranged(
        int ClassId,
        string ClassTitle,
        string CourseName,
        int TeacherId,
        int EnrollmentId,
        (int Id, string Email, string Name) Student);

    /// <summary>A class made from a course, with the default teacher and one enrolled student.</summary>
    private async Task<Arranged> ArrangeClassAsync()
    {
        var director = await LoginAsync("director@institute.local", Admin);
        var teacherId = await UserIdAsync("teacher@institute.local");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var program = await PostAsync(director, "/api/Courses", new { name = $"Prog {suffix}", code = $"E{suffix}" });
        program.EnsureSuccessStatusCode();
        var catalogCourseId = IdOf(await program.Content.ReadAsStringAsync());
        var courseName = $"Course {suffix}";
        var course = await PostAsync(director, "/api/Courses", new { code = Guid.NewGuid().ToString("N"),   name = courseName});
        course.EnsureSuccessStatusCode();
        var courseId = IdOf(await course.Content.ReadAsStringAsync());

        var termId = (await GetDataAsync(director, "/api/Terms"))[0].GetProperty("id").GetInt32();
        var classTitle = $"Class {suffix}";
        var cls = await PostAsync(director, "/api/Classes", new { courseId = courseId, level = "B1", plannedSessionCount = 12, sessionDurationMinutes = 60,  termId, teacherUserId = teacherId, title = classTitle, capacity = 10 });
        cls.EnsureSuccessStatusCode();
        var classId = IdOf(await cls.Content.ReadAsStringAsync());

        var student = await CreateStudentAsync(director);
        var enroll = await PostAsync(director, $"/api/Classes/{classId}/enroll", new { studentUserId = student.Id });
        enroll.EnsureSuccessStatusCode();
        return new Arranged(classId, classTitle, courseName, teacherId, IdOf(await enroll.Content.ReadAsStringAsync()), student);
    }

    private async Task<int> IssueInvoiceAsync(string token, Arranged f, decimal amount)
    {
        using var fee = new HttpRequestMessage(HttpMethod.Put, "/api/FeePlans")
        {
            Content = JsonContent.Create(new { classId = f.ClassId, title = "Fee", amount })
        };
        fee.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var res = await PostAsync(token, "/api/Invoices", new { enrollmentId = f.EnrollmentId });
        res.EnsureSuccessStatusCode();
        return IdOf(await res.Content.ReadAsStringAsync());
    }

    private async Task<int> FinishPlacementTestAsync(string token)
    {
        var testId = (await GetDataAsync(token, "/api/Placement"))[0].GetProperty("id").GetInt32();
        var detail = await GetDataAsync(token, $"/api/Placement/{testId}");
        var answers = detail.GetProperty("questions").EnumerateArray().Select(q => new
        {
            questionId = q.GetProperty("id").GetInt32(),
            choiceId = q.GetProperty("choices")[0].GetProperty("id").GetInt32()
        }).ToList();
        var res = await PostAsync(token, $"/api/Placement/{testId}/attempts", new { answers });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return IdOf(await res.Content.ReadAsStringAsync());
    }

    private async Task SweepAsync(DateTime nowUtc)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<NotificationSweeps>().RunAsync(nowUtc, CancellationToken.None);
    }

    private List<UserNotificationMessage> DrainQueue()
    {
        var reader = _factory.Services.GetRequiredService<NotificationQueue>().Reader;
        var messages = new List<UserNotificationMessage>();
        while (reader.TryRead(out var message))
            messages.Add(message);
        return messages;
    }

    private async Task<int> UserIdAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Users
            .Where(u => u.Email == email).Select(u => u.Id).FirstAsync();
    }

    private async Task<int> RowCountAsync(int userId, string template, int relatedId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications
            .CountAsync(n => n.UserId == userId && n.TemplateKey == template && n.RelatedEntityId == relatedId);
    }

    private async Task<InAppNotification> SingleRowAsync(int userId, string template, int relatedId)
    {
        using var scope = _factory.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications
            .Where(n => n.UserId == userId && n.TemplateKey == template && n.RelatedEntityId == relatedId)
            .ToListAsync();
        return Assert.Single(rows);
    }

    private static int IdOf(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("data").GetProperty("id").GetInt32();

    private async Task<(int Id, string Email, string Name)> CreateStudentAsync(string token)
    {
        var email = $"evt{Guid.NewGuid():N}"[..12] + "@institute.local";
        var name = $"Learner {Guid.NewGuid():N}"[..16];
        var res = await PostAsync(token, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = (name).Split(' ', 2)[0],
    lastName = (name).Contains(' ') ? (name)[((name).IndexOf(' ') + 1)..] : "Fixture",
    password = StudentPassword,
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        res.EnsureSuccessStatusCode();
        return (IdOf(await res.Content.ReadAsStringAsync()), email, name);
    }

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
