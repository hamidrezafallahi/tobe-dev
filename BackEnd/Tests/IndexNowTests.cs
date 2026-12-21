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

    [Theory]
    [InlineData("/")]
    [InlineData("/grammar")]
    [InlineData("/grammar/punctuation-and-clause-boundaries")]
    [InlineData("/articles/example")]
    [InlineData("/courses/1")]
    [InlineData("/teachers/1")]
    public void Root_relative_paths_are_canonical(string path)
    {
        Assert.True(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, path, out var url));
        Assert.Equal(SiteUrl + (path == "/" ? "" : path), url);
    }

    [Theory]
    [InlineData("//2blanguage.com/grammar")]
    [InlineData("//example.com/grammar")]
    [InlineData("http://2blanguage.com/grammar")]
    [InlineData("file:///grammar")]
    [InlineData("/dashboard")]
    [InlineData("/api/courses")]
    [InlineData("/account")]
    public void Unsafe_urls_are_rejected(string path) =>
        Assert.False(IndexNowUrlPolicy.TryNormalizePublicUrl(SiteUrl, path, out _));

    [Fact]
    public async Task Empty_and_invalid_configuration_return_explicit_skips()
    {
        var handler = new StubHandler(HttpStatusCode.OK);
        var empty = await CreateService(true, "Production", handler).SubmitAsync(["/dashboard"]);
        Assert.Equal(IndexNowSubmissionOutcome.Skipped, empty.Outcome);
        Assert.Equal("no_valid_urls", empty.ErrorCode);
        var disabled = await CreateService(false, "Production", handler).SubmitAsync(["/grammar"]);
        Assert.Equal("configuration_invalid", disabled.ErrorCode);
        Assert.Equal(0, handler.Calls);
    }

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
        var accepted = await service.SubmitAsync(["/courses/1", "https://2blanguage.com/dashboard"]);
        Assert.Equal(IndexNowSubmissionOutcome.Accepted, accepted.Outcome);
        Assert.Equal(1, ok.Calls);
        Assert.Contains("\"host\":\"2blanguage.com\"", ok.LastBody);
        Assert.Contains("/courses/1", ok.LastBody);
        Assert.DoesNotContain("/dashboard", ok.LastBody);

        var retry = new StubHandler(HttpStatusCode.TooManyRequests);
        var result = await CreateService(true, "Production", retry).SubmitAsync(["https://2blanguage.com/faq"]);
        Assert.Equal(IndexNowSubmissionOutcome.Retryable, result.Outcome);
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
