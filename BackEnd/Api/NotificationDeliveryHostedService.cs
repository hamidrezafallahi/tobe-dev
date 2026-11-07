using System.Text.Json;
using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api;

/// <summary>Carries one saved notification to the users' open pages (SignalR) and their devices (Web Push).</summary>
public static class NotificationDelivery
{
    private static readonly JsonSerializerOptions PayloadJson = new(JsonSerializerDefaults.Web);

    public static async Task DeliverAsync(
        UserNotificationMessage message,
        IUnitOfWork db,
        IPushSender push,
        IHubContext<NotificationsHub> hub,
        int maxConcurrentSends,
        CancellationToken ct)
    {
        if (message.UserIds.Count == 0)
            return;

        await hub.Clients
            .Users(message.UserIds.Select(id => id.ToString()).ToList())
            .SendAsync("NotificationCreated", new { message.Title, message.Body, message.Url }, ct);

        if (!push.Enabled)
            return;

        var pushUserIds = message.UserIds.Except(message.PushMutedUserIds ?? []).ToList();
        var subscriptions = await db.WebPushSubscriptions
            .Where(s => pushUserIds.Contains(s.UserId))
            .ToListAsync(ct);
        if (subscriptions.Count == 0)
            return;

        var unreadByUser = await db.InAppNotifications
            .Where(n => pushUserIds.Contains(n.UserId) && n.ReadAt == null)
            .GroupBy(n => n.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        using var gate = new SemaphoreSlim(Math.Max(1, maxConcurrentSends));
        var results = await Task.WhenAll(subscriptions.Select(async subscription =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var payload = JsonSerializer.Serialize(new
                {
                    message.Title,
                    message.Body,
                    message.Url,
                    message.Tag,
                    message.Urgent,
                    message.ActionLabel,
                    message.RelatedEntityType,
                    message.RelatedEntityId,
                    Badge = unreadByUser.GetValueOrDefault(subscription.UserId)
                }, PayloadJson);
                var target = new PushTarget(subscription.Endpoint, subscription.P256dh, subscription.Auth);
                return (subscription, result: await push.SendAsync(target, payload, ct));
            }
            finally
            {
                gate.Release();
            }
        }));

        var gone = results.Where(r => r.result == PushSendResult.Gone).ToList();
        if (gone.Count == 0)
            return;

        foreach (var (subscription, _) in gone)
            db.WebPushSubscriptions.Remove(subscription);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class NotificationDeliveryHostedService(
    NotificationQueue queue,
    IServiceScopeFactory scopes,
    IHubContext<NotificationsHub> hub,
    IOptions<WebPushOptions> options,
    ILogger<NotificationDeliveryHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await NotificationDelivery.DeliverAsync(
                    message,
                    scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
                    scope.ServiceProvider.GetRequiredService<IPushSender>(),
                    hub,
                    options.Value.MaxConcurrentSends,
                    stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Notification delivery failed.");
            }
        }
    }
}

/// <summary>Runs the reminders that reach people without them opening the site.</summary>
public sealed class NotificationSweepHostedService(
    IServiceScopeFactory scopes,
    ILogger<NotificationSweepHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<NotificationSweeps>().RunAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Notification sweep failed.");
            }
        }
    }
}

public sealed class SessionStartReminderHostedService(
    IServiceScopeFactory scopes,
    INotificationQueue queue,
    IOptions<WebPushOptions> options,
    ILogger<SessionStartReminderHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var leadMinutes = options.Value.ClassReminderMinutes;
        if (leadMinutes <= 0)
            return;

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await SessionStartReminder.SendDueAsync(
                    scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
                    queue,
                    DateTime.UtcNow,
                    leadMinutes,
                    stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Class reminder sweep failed.");
            }
        }
    }
}
