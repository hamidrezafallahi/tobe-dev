using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Application.Features.LiveSessions;
using Microsoft.AspNetCore.SignalR;

namespace Api;

/// <summary>
/// Every minute, closes live sessions whose class time ended (plus <see cref="LiveSessionAutoClose.Grace"/>)
/// and tells anyone still in the room, exactly as when the teacher ends it; then ends recordings whose recorder
/// went silent (<see cref="LiveSessionAutoClose.RecorderSilence"/>). Lives in Api for the hub context.
/// Not registered in Testing.
/// </summary>
public class LiveSessionAutoCloseHostedService(
    IServiceScopeFactory scopes,
    IHubContext<ClassroomHub> hub,
    ILogger<LiveSessionAutoCloseHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var recordings = scope.ServiceProvider.GetRequiredService<IRecordingFileStore>();
                var closed = await LiveSessionAutoClose.ApplyAsync(db, DateTime.UtcNow, stoppingToken, recordings);
                foreach (var s in closed)
                    await ClassroomHub.BroadcastSessionEndedAsync(hub, s.RoomCode, s.Id);
                if (closed.Count > 0)
                    logger.LogInformation("Auto-closed {Count} live sessions past their class time.", closed.Count);

                var silent = await LiveSessionAutoClose.FinishSilentRecordingsAsync(db, recordings, DateTime.UtcNow, stoppingToken);
                foreach (var r in silent)
                    await ClassroomHub.BroadcastRecordingChangedAsync(hub, r.RoomCode, r.Session);
                if (silent.Count > 0)
                    logger.LogInformation("Ended {Count} recordings whose recorder stopped sending.", silent.Count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Live session auto-close sweep failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
