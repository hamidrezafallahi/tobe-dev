using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api;
using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class FakePushSender : IPushSender
{
    public ConcurrentBag<(PushTarget Target, string Payload)> Sent { get; } = [];
    public ConcurrentDictionary<string, PushSendResult> Results { get; } = new();

    public bool Enabled => true;

    public string? PublicKey => "test-public-key";

    public Task<PushSendResult> SendAsync(PushTarget target, string payloadJson, CancellationToken cancellationToken)
    {
        Sent.Add((target, payloadJson));
        return Task.FromResult(Results.GetValueOrDefault(target.Endpoint, PushSendResult.Delivered));
    }
}

public sealed class WebPushApiFactory : InstituteApiFactory
{
    public FakePushSender Push { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(Push);
        });
    }
}

public class WebPushNotificationTests : IClassFixture<WebPushApiFactory>
{
    private readonly WebPushApiFactory _factory;
    private readonly HttpClient _client;

    public WebPushNotificationTests(WebPushApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/abc", true)]
    [InlineData("https://db5p.notify.windows.com/w/?token=abc", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com.evil.example/abc", false)]
    [InlineData("https://user@fcm.googleapis.com/abc", false)]
    [InlineData("https://backend:8080/api/Users", false)]
    [InlineData("https://127.0.0.1/abc", false)]
    [InlineData("not a url", false)]
    public void Only_browser_push_services_are_accepted(string endpoint, bool allowed) =>
        Assert.Equal(allowed, WebPushEndpoint.IsAllowed(endpoint));

    [Fact]
    public async Task Config_gives_the_public_key_to_signed_in_users_only()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/PushSubscriptions/config")).StatusCode);

        var token = await LoginAsync("student@institute.local", "ChangeMe!123");
        var config = await GetJsonAsync(token, "/api/PushSubscriptions/config");
        Assert.True(config.GetProperty("data").GetProperty("enabled").GetBoolean());
        Assert.Equal("test-public-key", config.GetProperty("data").GetProperty("publicKey").GetString());
    }

    [Fact]
    public async Task An_endpoint_outside_the_push_services_is_refused()
    {
        var token = await LoginAsync("student@institute.local", "ChangeMe!123");
        var res = await SaveAsync(token, "https://attacker.example/collect");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Announcement_reaches_the_students_devices_only()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacher = await LoginAsync("teacher@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var outsider = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        var studentEndpoint = NewEndpoint();
        var outsiderEndpoint = NewEndpoint();
        (await SaveAsync(await LoginAsync(student.Email, "Student#12345"), studentEndpoint)).EnsureSuccessStatusCode();
        (await SaveAsync(await LoginAsync(outsider.Email, "Student#12345"), outsiderEndpoint)).EnsureSuccessStatusCode();

        const string body = "کلاس امروز ده دقیقه دیرتر شروع می‌شود.";
        using var post = AuthedJson(teacher, HttpMethod.Post, "/api/Announcements", new { classId, body });
        (await _client.SendAsync(post)).EnsureSuccessStatusCode();

        var message = DrainQueue().Single(m => m.Tag.StartsWith("announcement-") && m.UserIds.Contains(student.Id));
        Assert.Equal([student.Id], message.UserIds);
        Assert.EndsWith($" · {body}", message.Body);
        Assert.Equal("/dashboard", message.Url);

        await DeliverAsync(message);

        var (target, payload) = Assert.Single(_factory.Push.Sent, s => s.Target.Endpoint == studentEndpoint);
        Assert.DoesNotContain(_factory.Push.Sent, s => s.Target.Endpoint == outsiderEndpoint);
        Assert.Equal("p256", target.P256dh);
        var json = JsonDocument.Parse(payload).RootElement;
        Assert.EndsWith($" · {body}", json.GetProperty("body").GetString());
        Assert.Equal("/dashboard", json.GetProperty("url").GetString());
        Assert.StartsWith("announcement-", json.GetProperty("tag").GetString());
        // The enrollment notification is unread too.
        Assert.Equal(2, json.GetProperty("badge").GetInt32());
    }

    [Fact]
    public async Task A_subscription_the_push_service_says_is_gone_is_deleted()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director);
        var token = await LoginAsync(student.Email, "Student#12345");
        var goneEndpoint = NewEndpoint();
        var liveEndpoint = NewEndpoint();
        (await SaveAsync(token, goneEndpoint)).EnsureSuccessStatusCode();
        (await SaveAsync(token, liveEndpoint)).EnsureSuccessStatusCode();
        _factory.Push.Results[goneEndpoint] = PushSendResult.Gone;

        await DeliverAsync(new UserNotificationMessage([student.Id], "t", "b", "/dashboard", "x"));

        Assert.Equal([liveEndpoint], await EndpointsOfAsync(student.Id));
    }

    [Fact]
    public async Task The_same_browser_moves_to_whoever_signed_in_last()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var first = await CreateStudentAsync(director);
        var second = await CreateStudentAsync(director);
        var endpoint = NewEndpoint();

        (await SaveAsync(await LoginAsync(first.Email, "Student#12345"), endpoint)).EnsureSuccessStatusCode();
        (await SaveAsync(await LoginAsync(second.Email, "Student#12345"), endpoint)).EnsureSuccessStatusCode();

        Assert.Empty(await EndpointsOfAsync(first.Id));
        Assert.Equal([endpoint], await EndpointsOfAsync(second.Id));
    }

    [Fact]
    public async Task A_user_removes_only_their_own_subscription()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var owner = await CreateStudentAsync(director);
        var other = await CreateStudentAsync(director);
        var ownerToken = await LoginAsync(owner.Email, "Student#12345");
        var endpoint = NewEndpoint();
        (await SaveAsync(ownerToken, endpoint)).EnsureSuccessStatusCode();

        (await RemoveAsync(await LoginAsync(other.Email, "Student#12345"), endpoint)).EnsureSuccessStatusCode();
        Assert.Equal([endpoint], await EndpointsOfAsync(owner.Id));

        (await RemoveAsync(ownerToken, endpoint)).EnsureSuccessStatusCode();
        Assert.Empty(await EndpointsOfAsync(owner.Id));
    }

    [Fact]
    public async Task One_user_keeps_at_most_ten_devices_newest_first()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var student = await CreateStudentAsync(director);
        var token = await LoginAsync(student.Email, "Student#12345");

        var endpoints = Enumerable.Range(0, SavePushSubscriptionCommandHandler.MaxDevicesPerUser + 2)
            .Select(_ => NewEndpoint())
            .ToList();
        foreach (var endpoint in endpoints)
            (await SaveAsync(token, endpoint)).EnsureSuccessStatusCode();

        var kept = await EndpointsOfAsync(student.Id);
        Assert.Equal(SavePushSubscriptionCommandHandler.MaxDevicesPerUser, kept.Count);
        Assert.Contains(endpoints[^1], kept);
    }

    [Fact]
    public async Task Class_start_reminder_goes_to_students_and_teacher_once()
    {
        var director = await LoginAsync("director@institute.local", "ChangeMe!123");
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var student = await CreateStudentAsync(director);
        var classId = await CreateClassAsync(director, teacherId);
        await EnrollAsync(director, classId, student.Id);

        var now = new DateTime(2031, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        int soonId;
        int laterId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var soon = ClassSessionOccurrence.Create(classId, now.AddMinutes(14), now.AddMinutes(74), 901);
            var later = ClassSessionOccurrence.Create(classId, now.AddMinutes(40), now.AddMinutes(100), 902);
            db.ClassSessionOccurrences.Add(soon);
            db.ClassSessionOccurrences.Add(later);
            await db.SaveChangesAsync();
            soonId = soon.Id;
            laterId = later.Id;
        }
        DrainQueue();

        await RunReminderAsync(now);
        await RunReminderAsync(now.AddMinutes(1));

        var message = Assert.Single(DrainQueue());
        Assert.Equal($"session-{soonId}", message.Tag);
        Assert.Contains(student.Id, message.UserIds);
        Assert.Contains(teacherId, message.UserIds);
        Assert.Contains("۱۴", message.Body);

        using var check = _factory.Services.CreateScope();
        var rows = check.ServiceProvider.GetRequiredService<IUnitOfWork>().InAppNotifications;
        Assert.Equal(1, await rows.CountAsync(n =>
            n.UserId == student.Id
            && n.TemplateKey == InAppNotification.TemplateSessionStartingSoon
            && n.RelatedEntityId == soonId));
        Assert.False(await rows.AnyAsync(n =>
            n.TemplateKey == InAppNotification.TemplateSessionStartingSoon
            && n.RelatedEntityId == laterId));
    }

    private async Task RunReminderAsync(DateTime nowUtc)
    {
        using var scope = _factory.Services.CreateScope();
        await SessionStartReminder.SendDueAsync(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<INotificationQueue>(),
            nowUtc,
            15,
            CancellationToken.None);
    }

    private async Task DeliverAsync(UserNotificationMessage message)
    {
        using var scope = _factory.Services.CreateScope();
        await NotificationDelivery.DeliverAsync(
            message,
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<IPushSender>(),
            scope.ServiceProvider.GetRequiredService<IHubContext<NotificationsHub>>(),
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

    private async Task<List<string>> EndpointsOfAsync(int userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().WebPushSubscriptions
            .Where(s => s.UserId == userId)
            .Select(s => s.Endpoint)
            .ToListAsync();
    }

    private static string NewEndpoint() => $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";

    private async Task<HttpResponseMessage> SaveAsync(string token, string endpoint)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/PushSubscriptions", new
        {
            endpoint,
            p256dh = "p256",
            auth = "secret"
        });
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> RemoveAsync(string token, string endpoint)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/PushSubscriptions/remove", new { endpoint });
        return await _client.SendAsync(req);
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
            title = $"Push {Guid.NewGuid():N}"[..14],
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

    private async Task<(int Id, string Email)> CreateStudentAsync(string token)
    {
        var email = $"stu{Guid.NewGuid():N}"[..12] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Push",
    lastName = "Student",
    password = "Student#12345",
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        var id = JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
        return (id, email);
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
