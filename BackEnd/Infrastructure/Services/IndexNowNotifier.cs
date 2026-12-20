using System.Text.Json;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageInstitute.Infrastructure.Services;

/// <summary>For explicit post-commit notifications. EF writes use the atomic interceptor instead.</summary>
public sealed class IndexNowNotifier(IndexNowService indexNow, IServiceScopeFactory scopes) : IIndexNowNotifier
{
    public async Task NotifyAsync(IEnumerable<string> relativePaths, CancellationToken cancellationToken = default)
    {
        if (!indexNow.IsConfigured) return;
        var urls = IndexNowUrlPolicy.ExpandPublicUrls(indexNow.SiteUrl, relativePaths);
        if (urls.Count == 0) return;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.IndexNowOutbox.Add(new IndexNowOutboxMessage { PathsJson = JsonSerializer.Serialize(urls) });
        await db.SaveChangesAsync(cancellationToken);
    }
}
