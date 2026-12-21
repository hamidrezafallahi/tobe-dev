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
        logger.LogInformation("IndexNow worker started; configured: {IsConfigured}.", indexNow.IsConfigured);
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
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!indexNow.IsConfigured)
        {
            var skipped = await db.IndexNowOutbox.Where(x => x.CompletedAtUtc == null && x.LeaseId == null
                    && x.ErrorCode != "configuration_invalid")
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ErrorCode, "configuration_invalid"), ct);
            if (skipped > 0)
                logger.LogWarning("IndexNow retained {MessageCount} pending messages: {ErrorCode}.", skipped, "configuration_invalid");
            return false;
        }
        var now = DateTime.UtcNow;
        var ids = await db.IndexNowOutbox.AsNoTracking()
            .Where(x => x.CompletedAtUtc == null && x.AvailableAtUtc <= now)
            .OrderBy(x => x.AvailableAtUtc).Select(x => x.Id).Take(50).ToArrayAsync(ct);
        if (ids.Length == 0) return false;
        var lease = Guid.NewGuid();
        // Atomic compare-and-set: concurrent workers cannot claim the same available row.
        var claimed = await db.IndexNowOutbox.Where(x => ids.Contains(x.Id) && x.CompletedAtUtc == null && x.AvailableAtUtc <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LeaseId, lease)
                .SetProperty(x => x.AvailableAtUtc, now.AddMinutes(10))
                .SetProperty(x => x.Attempts, x => x.Attempts + 1), ct);
        if (claimed == 0) return true;
        var messages = await db.IndexNowOutbox.AsNoTracking().Where(x => x.LeaseId == lease).ToListAsync(ct);
        logger.LogInformation("IndexNow claimed {MessageCount} outbox messages with lease {LeaseId}.", messages.Count, lease);
        try
        {
            if (!indexNow.IsConfigured) throw new IndexNowSkippedException("configuration_invalid");
            logger.LogDebug("IndexNow extracted {PathCount} paths from {MessageCount} claimed messages.",
                messages.Sum(message => (JsonSerializer.Deserialize<string[]>(message.PathsJson) ?? []).Length), messages.Count);
            // Do not let a valid neighbour turn an empty/invalid notification into success.
            var invalidIds = messages.Where(message =>
                IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl,
                    JsonSerializer.Deserialize<string[]>(message.PathsJson) ?? []).Count == 0)
                .Select(message => message.Id).ToArray();
            if (invalidIds.Length > 0)
            {
                await db.IndexNowOutbox.Where(x => x.LeaseId == lease && invalidIds.Contains(x.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.AddHours(1))
                        .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, "no_valid_urls"), ct);
                logger.LogWarning("IndexNow skipped {MessageCount} outbox messages with zero normalized URLs; retained pending with {ErrorCode}.", invalidIds.Length, "no_valid_urls");
                messages.RemoveAll(x => invalidIds.Contains(x.Id));
                if (messages.Count == 0) return true;
            }
            var paths = messages.SelectMany(message => JsonSerializer.Deserialize<string[]>(message.PathsJson) ?? []).ToHashSet(StringComparer.Ordinal);
            logger.LogDebug("IndexNow extracted {PathCount} distinct paths from {MessageCount} messages.", paths.Count, messages.Count);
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
            logger.LogDebug("IndexNow expanded {PathCount} paths to {UrlCount} normalized URLs.", paths.Count, urls.Count);
            if (urls.Count == 0) throw new IndexNowSkippedException("no_valid_urls");
            foreach (var batch in urls.Chunk(IndexNowService.MaxBatch))
            {
                // Renew before each bounded HTTP batch; expired leases may be owned by another worker.
                var renewed = await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.AddMinutes(10)), ct);
                if (renewed == 0) return true;
                var result = await indexNow.SubmitAsync(batch, ct);
                switch (result.Outcome)
                {
                    case IndexNowSubmissionOutcome.Accepted: break;
                    case IndexNowSubmissionOutcome.Rejected: throw new IndexNowRejectedException(result.StatusCode!.Value);
                    case IndexNowSubmissionOutcome.Retryable: throw new IndexNowRetryableException("IndexNow submission is retryable.");
                    default: throw new IndexNowSkippedException(result.ErrorCode ?? "no_http_submission");
                }
            }
            var completed = await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, (string?)null), ct);
            logger.LogInformation("IndexNow successfully completed {MessageCount} outbox messages after accepted HTTP submissions.", completed);
        }
        catch (IndexNowRejectedException ex)
        {
            await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, "rejected_" + ex.Status), ct);
            logger.LogError("IndexNow rejected lease {LeaseId} with HTTP {Status}; retained for operator review.", lease, ex.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // Unlimited bounded-backoff retries. A crash leaves a lease that expires automatically.
            var delay = TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, Math.Min(messages.Max(x => x.Attempts) - 1, 7))));
            var errorCode = ex is IndexNowSkippedException skipped ? skipped.ErrorCode
                : ex is IndexNowRetryableException ? "submission_retryable"
                : ex is JsonException ? "invalid_paths_json" : "submission_failed";
            await db.IndexNowOutbox.Where(x => x.LeaseId == lease)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.Add(delay))
                    .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, errorCode), ct);
            logger.LogWarning(ex, "IndexNow lease {LeaseId} will retry in {DelaySeconds}s with {ErrorCode}.", lease, delay.TotalSeconds, errorCode);
        }
        return true;
    }
}
