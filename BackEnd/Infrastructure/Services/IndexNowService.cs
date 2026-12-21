using System.Net.Http.Json;
using System.Text.Json.Serialization;
using LanguageInstitute.Application.Common.IndexNow;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageInstitute.Infrastructure.Services;

public sealed class IndexNowService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<IndexNowService> logger)
{
    public const string HttpClientName = "IndexNow";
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

    public async Task<IndexNowSubmissionResult> SubmitAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            logger.LogWarning("IndexNow submission skipped: {ErrorCode}.", "configuration_invalid");
            return new(IndexNowSubmissionOutcome.Skipped, "configuration_invalid");
        }

        var accepted = new List<string>();
        foreach (var url in urls)
        {
            if (!IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, url, out var normalized))
            {
                logger.LogInformation("IndexNow skipped a non-canonical or private URL.");
                continue;
            }

            if (!accepted.Contains(normalized, StringComparer.Ordinal)) accepted.Add(normalized);
        }

        logger.LogDebug("IndexNow normalized {InputCount} inputs to {UrlCount} URLs.", urls.Count, accepted.Count);
        if (accepted.Count == 0)
        {
            logger.LogWarning("IndexNow submission skipped: {ErrorCode}.", "no_valid_urls");
            return new(IndexNowSubmissionOutcome.Skipped, "no_valid_urls");
        }

        if (!IndexNowUrlPolicy.TryCreateSiteUri(SiteUrl, out var site))
            return new(IndexNowSubmissionOutcome.Skipped, "configuration_invalid");

        try
        {
            int? status = null;
            foreach (var batch in accepted.Chunk(MaxBatch))
                status = await SubmitBatchAsync(site, batch, cancellationToken);
            return new(IndexNowSubmissionOutcome.Accepted, StatusCode: status);
        }
        catch (IndexNowRejectedException ex)
        {
            return new(IndexNowSubmissionOutcome.Rejected, "rejected_" + ex.Status, ex.Status);
        }
        catch (IndexNowHttpRetryableException ex)
        {
            return new(IndexNowSubmissionOutcome.Retryable, "submission_retryable", ex.StatusCode);
        }
        catch (IndexNowRetryableException)
        {
            return new(IndexNowSubmissionOutcome.Retryable, "submission_retryable");
        }
    }

    private async Task<int> SubmitBatchAsync(Uri site, string[] batch, CancellationToken cancellationToken)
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
            logger.LogInformation("IndexNow submitting HTTP POST for {UrlCount} URLs.", batch.Length);
            response = await client.PostAsJsonAsync(Endpoint, payload, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            logger.LogWarning(ex, "IndexNow request failed for {Count} URL(s); the notification will be retried.", batch.Length);
            throw new IndexNowRetryableException("IndexNow endpoint was unreachable.", ex);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            logger.LogInformation("IndexNow HTTP response {StatusCode} for {UrlCount} URLs.", status, batch.Length);
            if (IndexNowUrlPolicy.IsAcceptedStatus(status))
            {

                logger.LogInformation(
                    "IndexNow accepted {Count} URL(s) with HTTP {StatusCode}. Acceptance is a receipt, not proof of indexing.",
                    batch.Length,
                    status);
                return status;
            }

            if (IndexNowUrlPolicy.IsRetryableStatus(status))
            {
                logger.LogWarning("IndexNow returned retryable HTTP {StatusCode} for {Count} URL(s).", status, batch.Length);
                throw new IndexNowHttpRetryableException(status);
            }

            logger.LogError(
                "IndexNow rejected {Count} URL(s) with HTTP {StatusCode}. The notification will not be retried.",
                batch.Length,
                status);
            throw new IndexNowRejectedException(status);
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

public sealed class IndexNowRejectedException(int status) : Exception($"IndexNow rejected HTTP {status}.")
{
    public int Status { get; } = status;
}

public enum IndexNowSubmissionOutcome { Accepted, Skipped, Rejected, Retryable }

public sealed record IndexNowSubmissionResult(IndexNowSubmissionOutcome Outcome, string? ErrorCode = null, int? StatusCode = null);

internal sealed class IndexNowSkippedException(string code) : Exception("IndexNow submission skipped.")
{
    public string ErrorCode { get; } = code;
}

internal sealed class IndexNowHttpRetryableException(int statusCode) : Exception($"IndexNow returned HTTP {statusCode}.")
{
    public int StatusCode { get; } = statusCode;
}
