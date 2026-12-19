using System.Net.Http.Json;
using System.Text.Json.Serialization;
using LanguageInstitute.Application.Common.IndexNow;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class IndexNowService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    IMemoryCache cache,
    ILogger<IndexNowService> logger)
{
    public const string HttpClientName = "IndexNow";
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromMinutes(2);
    public const int MaxBatch = 100;

    public bool IsConfigured
    {
        get
        {
            if (!configuration.GetValue("IndexNow:Enabled", false))
                return false;
            if (!environment.IsProduction() && !configuration.GetValue("IndexNow:AllowNonProduction", false))
                return false;
            if (!IndexNowUrlPolicy.IsValidKey(configuration["IndexNow:Key"]))
                return false;
            if (!IndexNowUrlPolicy.TryCreateSiteUri(SiteUrl, out _))
                return false;
            return IndexNowUrlPolicy.IsTrustedEndpoint(Endpoint);
        }
    }

    public string SiteUrl =>
        configuration["IndexNow:SiteUrl"]
        ?? configuration["AgentInterface:PublicOrigin"]
        ?? string.Empty;

    public string Endpoint =>
        string.IsNullOrWhiteSpace(configuration["IndexNow:Endpoint"])
            ? "https://api.indexnow.org/indexnow"
            : configuration["IndexNow:Endpoint"]!.Trim();

    public async Task SubmitAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            logger.LogDebug("IndexNow is disabled or not configured; skipping notification.");
            return;
        }

        var accepted = new List<string>();
        foreach (var url in urls)
        {
            if (!IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, url, out var normalized))
            {
                logger.LogInformation("IndexNow skipped a non-canonical or private URL.");
                continue;
            }

            if (cache.TryGetValue("indexnow:" + normalized, out _))
                continue;
            accepted.Add(normalized);
        }

        if (accepted.Count == 0)
            return;

        if (!IndexNowUrlPolicy.TryCreateSiteUri(SiteUrl, out var site))
            return;

        foreach (var batch in accepted.Chunk(MaxBatch))
            await SubmitBatchAsync(site, batch, cancellationToken);
    }

    private async Task SubmitBatchAsync(Uri site, string[] batch, CancellationToken cancellationToken)
    {
        var key = configuration["IndexNow:Key"]!.Trim();
        var payload = new IndexNowPayload
        {
            Host = site.Host,
            Key = key,
            KeyLocation = $"{site.GetLeftPart(UriPartial.Authority).TrimEnd('/')}/{key}.txt",
            UrlList = [.. batch]
        };

        var client = httpClientFactory.CreateClient(HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.PostAsJsonAsync(Endpoint, payload, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            logger.LogWarning(ex, "IndexNow request failed for {Count} URL(s); the notification will be retried.", batch.Length);
            throw new IndexNowRetryableException("IndexNow endpoint was unreachable.", ex);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (IndexNowUrlPolicy.IsAcceptedStatus(status))
            {
                foreach (var url in batch)
                    cache.Set("indexnow:" + url, true, DuplicateWindow);

                logger.LogInformation(
                    "IndexNow accepted {Count} URL(s) with HTTP {StatusCode}. Acceptance is a receipt, not proof of indexing.",
                    batch.Length,
                    status);
                return;
            }

            if (IndexNowUrlPolicy.IsRetryableStatus(status))
            {
                logger.LogWarning("IndexNow returned retryable HTTP {StatusCode} for {Count} URL(s).", status, batch.Length);
                throw new IndexNowRetryableException($"IndexNow returned HTTP {status}.");
            }

            logger.LogError(
                "IndexNow rejected {Count} URL(s) with HTTP {StatusCode}. The notification will not be retried.",
                batch.Length,
                status);
        }
    }

    private sealed class IndexNowPayload
    {
        [JsonPropertyName("host")]
        public string Host { get; set; } = string.Empty;

        [JsonPropertyName("key")]
        public string Key { get; set; } = string.Empty;

        [JsonPropertyName("keyLocation")]
        public string KeyLocation { get; set; } = string.Empty;

        [JsonPropertyName("urlList")]
        public List<string> UrlList { get; set; } = [];
    }
}
