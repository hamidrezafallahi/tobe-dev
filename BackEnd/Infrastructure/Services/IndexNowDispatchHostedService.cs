using LanguageInstitute.Application.Common.IndexNow;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class IndexNowDispatchHostedService(
    IndexNowDispatchQueue queue,
    IndexNowService indexNow,
    ILogger<IndexNowDispatchHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var urls in queue.Reader.ReadAllAsync(stoppingToken))
        {
            var delay = TimeSpan.FromSeconds(1);
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                try
                {
                    await indexNow.SubmitAsync(urls, stoppingToken);
                    break;
                }
                catch (IndexNowRetryableException) when (attempt < 4 && !stoppingToken.IsCancellationRequested)
                {
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(50, 250));
                    await Task.Delay(delay + jitter, stoppingToken);
                    delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 20));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "IndexNow background submission failed for {Count} URL(s).", urls.Count);
                    break;
                }
            }
        }
    }
}
