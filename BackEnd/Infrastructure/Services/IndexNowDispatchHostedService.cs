using System.Text.Json;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class IndexNowDispatchHostedService(
    IServiceScopeFactory scopes,
    IndexNowService indexNow,
    ILogger<IndexNowDispatchHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await DispatchOnceAsync(stoppingToken)) continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "IndexNow outbox polling failed; persisted work is retained."); }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    internal async Task<bool> DispatchOnceAsync(CancellationToken ct)
    {
        // Disabled/misconfigured workers must leave rows pending.
        if (!indexNow.IsConfigured) return false;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var ids = await db.IndexNowOutbox.AsNoTracking()
            .Where(x => x.CompletedAtUtc == null && x.AvailableAtUtc <= now)
            .OrderBy(x => x.AvailableAtUtc).Select(x => x.Id).Take(50).ToArrayAsync(ct);
        if (ids.Length == 0) return false;
        var id = ids[0];
        var lease = Guid.NewGuid();
        // Atomic compare-and-set: concurrent workers cannot claim the same available row.
        var claimed = await db.IndexNowOutbox.Where(x => ids.Contains(x.Id) && x.CompletedAtUtc == null && x.AvailableAtUtc <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseId, lease)
                .SetProperty(x => x.AvailableAtUtc, now.AddMinutes(10))
                .SetProperty(x => x.Attempts, x => x.Attempts + 1), ct);
        if (claimed == 0) return true;
        var messages = await db.IndexNowOutbox.AsNoTracking().Where(x => x.LeaseId == lease).ToListAsync(ct);
        try
        {
            var paths = messages.SelectMany(message => JsonSerializer.Deserialize<string[]>(message.PathsJson) ?? []).ToHashSet(StringComparer.Ordinal);
            // Resolve generated identities after commit. Collection pages also depend on these
            // records, so this covers new IDs and dependent changes without publishing private URLs.
            if (paths.Contains(IndexNowPaths.Courses))
                foreach (var courseId in await db.Courses.AsNoTracking().Where(x => x.IsActive).Select(x => x.Id).ToListAsync(ct))
                    paths.Add(IndexNowPaths.Course(courseId));
            if (paths.Contains(IndexNowPaths.Teachers))
                foreach (var teacherId in await db.TeacherProfiles.AsNoTracking().Where(x => x.IsPublished).Select(x => x.Id).ToListAsync(ct))
                    paths.Add(IndexNowPaths.Teacher(teacherId));
            if (paths.Contains(IndexNowPaths.Articles))
                foreach (var slug in await db.Articles.AsNoTracking().Where(x => x.IsPublished).Select(x => x.Slug).ToListAsync(ct))
                    paths.Add(IndexNowPaths.Article(slug));
            if (paths.Contains(IndexNowPaths.Grammar))
                foreach (var slug in await db.GrammarLessons.AsNoTracking().Where(x => x.IsPublished).Select(x => x.Slug).ToListAsync(ct))
                    paths.Add(IndexNowPaths.GrammarLesson(slug));
            var urls = IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl, paths);
            foreach (var batch in urls.Chunk(IndexNowService.MaxBatch))
            {
                // Renew before each bounded HTTP batch; expired leases may be owned by another worker.
                var renewed = await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.AddMinutes(10)), ct);
                if (renewed == 0) return true;
                await indexNow.SubmitAsync(batch, ct);
            }
            await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, (string?)null), ct);
        }
        catch (IndexNowRejectedException ex)
        {
            await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, "rejected_" + ex.Status), ct);
            logger.LogError("IndexNow rejected outbox row {MessageId} with HTTP {Status}; retained for operator review.", id, ex.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // Unlimited bounded-backoff retries. A crash leaves a lease that expires automatically.
            var delay = TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, Math.Min(messages.Max(x => x.Attempts) - 1, 7))));
            await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.Add(delay))
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, "submission_failed"), ct);
            logger.LogWarning(ex, "IndexNow outbox submission failed; row {MessageId} will retry.", id);
        }
        return true;
    }
}
