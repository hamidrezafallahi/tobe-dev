using System.Net;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class IndexNowTests
{
    private const string SiteUrl = "https://2blanguage.com";
    private const string Key = "tobe-indexnow-test-key";

    [Fact]
    public void Public_education_urls_are_accepted_and_private_urls_are_rejected()
    {
        Assert.True(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "https://2blanguage.com/courses/1", out var course));
        Assert.Equal("https://2blanguage.com/courses/1", course);
        Assert.True(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "/articles/hello", out var article));
        Assert.Equal("https://2blanguage.com/articles/hello", article);
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "https://example.com/courses/1", out _));
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "https://2blanguage.com/dashboard", out _));
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "https://2blanguage.com/mcp", out _));
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, "https://2blanguage.com/courses/1?utm=1", out _));
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl("http://localhost", "/courses", out _));
        Assert.False(IndexNowUrlPolicy.IsTrustedEndpoint("https://evil.example/indexnow"));
        Assert.True(IndexNowUrlPolicy.IsTrustedEndpoint("https://api.indexnow.org/indexnow"));
    }

    [Fact]
    public void Duplicate_and_private_paths_are_collapsed()
    {
        var urls = IndexNowUrlPolicy.ExpandPublicUrls(SiteUrl, ["/courses", "courses", "/dashboard", "/mcp", "/articles/hello"]);
        Assert.Equal(["https://2blanguage.com/courses", "https://2blanguage.com/articles/hello"], urls);
    }

    [Fact]
    public async Task Disabled_or_non_production_configuration_does_not_submit()
    {
        var handler = new StubHandler(HttpStatusCode.OK);
        var disabled = CreateService(false, "Production", handler);
        Assert.False(disabled.IsConfigured);
        await disabled.SubmitAsync(["https://2blanguage.com/courses"]);
        Assert.Equal(0, handler.Calls);

        var development = CreateService(true, "Development", handler);
        Assert.False(development.IsConfigured);
        await development.SubmitAsync(["https://2blanguage.com/courses"]);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Production_submit_posts_official_payload_and_retries_transient_failures()
    {
        var ok = new StubHandler(HttpStatusCode.Accepted);
        var service = CreateService(true, "Production", ok);
        Assert.True(service.IsConfigured);
        await service.SubmitAsync(["https://2blanguage.com/courses/1", "https://2blanguage.com/dashboard"]);
        Assert.Equal(1, ok.Calls);
        Assert.Contains("\"host\":\"2blanguage.com\"", ok.LastBody);
        Assert.Contains("/courses/1", ok.LastBody);
        Assert.DoesNotContain("/dashboard", ok.LastBody);

        var retry = new StubHandler(HttpStatusCode.TooManyRequests);
        await Assert.ThrowsAsync<IndexNowRetryableException>(() =>
            CreateService(true, "Production", retry).SubmitAsync(["https://2blanguage.com/faq"]));
    }

    private static IndexNowService CreateService(bool enabled, string environment, StubHandler handler)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IndexNow:Enabled"] = enabled ? "true" : "false",
            ["IndexNow:Key"] = Key,
            ["IndexNow:SiteUrl"] = SiteUrl,
            ["IndexNow:Endpoint"] = "https://api.indexnow.org/indexnow"
        }).Build();
        return new IndexNowService(
            new StubFactory(handler),
            config,
            new StubEnvironment(environment),
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<IndexNowService>.Instance);
    }

    private sealed class StubEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StubFactory(StubHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.indexnow.org/")
        };
    }

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string LastBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastBody = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status);
        }
    }
}
