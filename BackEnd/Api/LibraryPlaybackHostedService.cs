using Api.Hubs;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>
/// Makes every uploaded audio/video file playable on every device: one file at a time (newest first, so what a
/// teacher just uploaded comes first), including files uploaded before this existed. Players get the copy
/// through Library/{id}/play; the original stays for download.
/// </summary>
public static class LibraryPlayback
{
    /// <summary>Checks (and if needed converts) the next file waiting. Returns it, or null when none waits.</summary>
    public static async Task<LibraryItem?> ConvertNextAsync(
        IUnitOfWork db,
        IMediaConverter converter,
        IWebHostEnvironment env,
        ILogger logger,
        CancellationToken ct)
    {
        var item = await db.LibraryItems
            .Where(i => i.PlaybackStatus == PlaybackStatus.Unchecked
                        && (i.MediaType == MediaType.Audio || i.MediaType == MediaType.Video))
            .OrderByDescending(i => i.Id)
            .FirstOrDefaultAsync(ct);
        if (item is null)
            return null;

        var source = FullPath(env, item.FilePath);
        if (source is null || !File.Exists(source))
        {
            item.SetPlaybackFailed();
            await db.SaveChangesAsync(ct);
            return item;
        }

        item.StartPlaybackConversion();
        await db.SaveChangesAsync(ct);

        var result = await converter.MakePlayableAsync(source, item.MediaType == MediaType.Video, ct);
        if (result.ToolMissing)
        {
            item.ResetPlaybackCheck();
            await db.SaveChangesAsync(ct);
            throw new ConverterMissingException(result.Error ?? "ffmpeg is not installed.");
        }

        if (!result.Ok)
        {
            logger.LogWarning("Library item {Id} could not be made playable: {Error}", item.Id, result.Error);
            item.SetPlaybackFailed();
        }
        else if (result.OutputPath is null)
        {
            item.SetPlaybackReady(null, null);
        }
        else
        {
            // Same folder as the original: "/uploads/library/x.mov" → "/uploads/library/x.play.mp4".
            var folder = item.FilePath[..(item.FilePath.LastIndexOfAny(['/', '\\']) + 1)];
            item.SetPlaybackReady(folder + Path.GetFileName(result.OutputPath), result.MimeType);
            logger.LogInformation("Library item {Id} converted for playback: {Path}", item.Id, item.PlaybackPath);
        }
        await db.SaveChangesAsync(ct);
        return item;
    }

    /// <summary>Full path of a stored "/uploads/…" path under wwwroot; null when it would leave wwwroot.</summary>
    public static string? FullPath(IWebHostEnvironment env, string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath) || LibraryFileStore.RelativeSegments(storedPath) is not { } segments)
            return null;
        var webRoot = Path.GetFullPath(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"));
        var full = Path.GetFullPath(Path.Combine([webRoot, .. segments]));
        return full.StartsWith(webRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? full
            : null;
    }

    public sealed class ConverterMissingException(string message) : Exception(message);
}

/// <summary>Runs <see cref="LibraryPlayback"/> in the background. Not registered in Testing.</summary>
public class LibraryPlaybackHostedService(
    IServiceScopeFactory scopes,
    IWebHostEnvironment env,
    IHubContext<ClassroomHub> hub,
    ILogger<LibraryPlaybackHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ToolMissingWait = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResumeInterruptedAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var converter = scope.ServiceProvider.GetRequiredService<IMediaConverter>();
                var done = await LibraryPlayback.ConvertNextAsync(db, converter, env, logger, stoppingToken);
                if (done is null)
                {
                    await Task.Delay(Idle, stoppingToken);
                    continue;
                }
                // Open classrooms reload their Files list; a player that could not play the original retries.
                ClassroomHub.MarkPlaybackStatus(done.Id, done.PlaybackStatus.ToString());
                await hub.Clients.All.SendAsync("LibraryPlaybackReady", new
                {
                    id = done.Id,
                    playbackStatus = done.PlaybackStatus.ToString()
                }, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (LibraryPlayback.ConverterMissingException ex)
            {
                logger.LogError("Audio/video conversion is off: {Reason} Install ffmpeg (it is in the Docker image) so every device can play class files.", ex.Message);
                await Task.Delay(ToolMissingWait, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Library playback conversion failed.");
                await Task.Delay(Idle, stoppingToken);
            }
        }
    }

    /// <summary>A restart mid-conversion leaves "Converting" rows behind: start them again.</summary>
    private async Task ResumeInterruptedAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var stuck = await db.LibraryItems.Where(i => i.PlaybackStatus == PlaybackStatus.Converting).ToListAsync(ct);
            foreach (var item in stuck)
                item.ResetPlaybackCheck();
            if (stuck.Count > 0)
                await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not reset interrupted conversions.");
        }
    }
}
