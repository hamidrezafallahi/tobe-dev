using System.Threading.Channels;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class IndexNowNotifier(
    IndexNowService indexNow,
    IndexNowDispatchQueue queue,
    ILogger<IndexNowNotifier> logger) : IIndexNowNotifier
{
    public Task NotifyAsync(IEnumerable<string> relativePaths, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!indexNow.IsConfigured)
                return Task.CompletedTask;

            var urls = IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl, relativePaths);
            if (urls.Count == 0)
                return Task.CompletedTask;

            if (!queue.TryEnqueue(urls))
                logger.LogWarning("IndexNow queue is full; dropped {Count} URL(s) after a successful content change.", urls.Count);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "IndexNow notification dispatch failed after a successful content change.");
        }

        return Task.CompletedTask;
    }
}

public sealed class IndexNowDispatchQueue
{
    private readonly Channel<IReadOnlyList<string>> _channel = Channel.CreateBounded<IReadOnlyList<string>>(
        new BoundedChannelOptions(256)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false
        });

    public ChannelReader<IReadOnlyList<string>> Reader => _channel.Reader;

    public bool TryEnqueue(IReadOnlyList<string> urls) => _channel.Writer.TryWrite(urls);
}
