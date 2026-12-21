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
            var requested = messages.ToDictionary(message => message.Id,
                message => JsonSerializer.Deserialize<string[]>(message.PathsJson) ?? []);
            var resolved = await IndexNowCatalogTargets.ResolveAsync(db, requested.Values.SelectMany(x => x), ct);
            var groups = messages.GroupBy(message =>
            {
                var targets = requested[message.Id].Select(path => resolved.GetValueOrDefault(path) ?? path);
                return JsonSerializer.Serialize(IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl, targets).Order(StringComparer.Ordinal));
            });
            // Coalesce identical notifications while keeping their outcomes independent of other URL sets.
            foreach (var group in groups)
                await DispatchGroupAsync(db, lease, group.ToArray(), JsonSerializer.Deserialize<string[]>(group.Key) ?? [], ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            await ScheduleRetryAsync(db.IndexNowOutbox.Where(x => x.LeaseId == lease), messages.Max(x => x.Attempts), ex, ct);
        }
        return true;
    }

    private async Task DispatchGroupAsync(AppDbContext db, Guid lease, IndexNowOutboxMessage[] messages, string[] urls, CancellationToken ct)
    {
        var ids = messages.Select(x => x.Id).ToArray();
        var rows = db.IndexNowOutbox.Where(x => x.LeaseId == lease && ids.Contains(x.Id));
        var attempted = new List<string>();
        try
        {
            if (!indexNow.IsConfigured) throw new IndexNowSkippedException("configuration_invalid");
            if (urls.Length == 0) throw new IndexNowSkippedException("no_valid_urls");
            foreach (var batch in urls.Chunk(IndexNowService.MaxBatch))
            {
                // Record only the batch being attempted, and renew this group's lease before HTTP.
                attempted.AddRange(batch);
                var attemptedJson = JsonSerializer.Serialize(attempted);
                var renewed = await rows.ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.AddMinutes(10))
                    .SetProperty(x => x.LastAttemptAtUtc, DateTime.UtcNow)
                    .SetProperty(x => x.LastHttpStatus, (int?)null)
                    .SetProperty(x => x.SubmittedUrlsJson, attemptedJson), ct);
                if (renewed == 0) return;
                var result = await indexNow.SubmitAsync(batch, ct);
                await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastHttpStatus, result.StatusCode), ct);
                switch (result.Outcome)
                {
                    case IndexNowSubmissionOutcome.Accepted: break;
                    case IndexNowSubmissionOutcome.Rejected: throw new IndexNowRejectedException(result.StatusCode!.Value);
                    case IndexNowSubmissionOutcome.Retryable: throw new IndexNowRetryableException("IndexNow submission is retryable.");
                    default: throw new IndexNowSkippedException(result.ErrorCode ?? "no_http_submission");
                }
            }
            var completed = await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, (string?)null), ct);
            logger.LogInformation("IndexNow successfully completed {MessageCount} outbox messages after accepted HTTP submissions.", completed);
        }
        catch (IndexNowRejectedException ex)
        {
            await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow)
                .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, "rejected_" + ex.Status), ct);
            logger.LogError("IndexNow rejected lease {LeaseId} group with HTTP {Status}; retained for operator review.", lease, ex.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            await ScheduleRetryAsync(rows, messages.Max(x => x.Attempts), ex, ct);
        }
    }

    private async Task ScheduleRetryAsync(IQueryable<IndexNowOutboxMessage> rows, int attempts, Exception ex, CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, Math.Min(attempts - 1, 7))));
        var errorCode = ex is IndexNowSkippedException skipped ? skipped.ErrorCode
            : ex is IndexNowRetryableException ? "submission_retryable"
            : ex is JsonException ? "invalid_paths_json" : "submission_failed";
        await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableAtUtc, DateTime.UtcNow.Add(delay))
            .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.ErrorCode, errorCode), ct);
        logger.LogWarning(ex, "IndexNow group will retry in {DelaySeconds}s with {ErrorCode}.", delay.TotalSeconds, errorCode);
    }
}
