using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.AgentInterface;
using LanguageInstitute.Application.Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class SeoAdministrationTests(InstituteApiFactory factory) : IClassFixture<InstituteApiFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/courses/2")]
    [InlineData("/articles/آموزش")]
    [InlineData("/articles/%D8%A2%D9%85%D9%88%D8%B2%D8%B4")]
    public void Educational_public_paths_allowed(string path) => Assert.True(SeoPublicRoutes.IsPublicPath(path));

    [Theory]
    [InlineData("/dashboard")]
    [InlineData("//evil.example")]
    [InlineData("/courses?token=x")]
    [InlineData("/articles/..")]
    [InlineData("/articles/%2e%2e")]
    [InlineData("/courses\n")]
    [InlineData("/mcp/service")]
    [InlineData("https://2blanguage.com/courses")]
    public void Private_or_aliased_paths_cannot_be_overridden(string path) => Assert.False(SeoPublicRoutes.IsPublicPath(path));

    [Fact]
    public void Administrative_mcp_grants_are_separate_and_revocable()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        Assert.False(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "inventory"));
        config["AgentInterface:ServiceEnabled"] = "true";
        config["AgentInterface:AdministrativeSeoClients:workload-seo-client"] = "true";
        Assert.True(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "inventory"));
        Assert.False(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "health"));
        Assert.False(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "analytics"));
        config["AgentInterface:AdministrativeSeoProbeClients:workload-seo-client"] = "true";
        Assert.True(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "health"));
        config["AgentInterface:AdministrativeSeoClients:workload-seo-client"] = "false";
        Assert.False(AdministrativeSeoTools.Allowed(config, "workload-seo-client", "health"));
    }

    [Fact]
    public async Task Rest_requires_director_and_public_resolver_is_bounded()
    {
        using var http = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/SeoSettings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/SeoOps/inventory")).StatusCode);
        var login = await http.PostAsJsonAsync("/api/Identity/login", new { email = "student@institute.local", password = "ChangeMe!123" });
        var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/SeoSettings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/SeoOps/inventory")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/SeoSettings/public?path=/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/SeoSettings/public?path=/courses")).StatusCode);
    }

    [Fact]
    public async Task Settings_roundtrip_and_specific_rules_override_prefixes()
    {
        using var http = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var seo = scope.ServiceProvider.GetRequiredService<ISeoOpsService>();
        var parent = await seo.SaveAsync(new SeoSetting { RoutePath = "/courses", MatchPrefix = true, TitleFa = "Courses", Priority = 1 }, default);
        var exact = await seo.SaveAsync(new SeoSetting { RoutePath = "/courses/12345", RobotsIndex = false, Priority = 1 }, default);
        Assert.Equal(exact.Id, (await seo.ResolveAsync("/courses/12345", default))!.Id);
        Assert.Equal(parent.Id, (await seo.ResolveAsync("/courses/54321", default))!.Id);
        Assert.Null(await seo.ResolveAsync("/courses-private", default));
        await Assert.ThrowsAsync<ArgumentException>(() => seo.SaveAsync(new SeoSetting { RoutePath = "/dashboard" }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => seo.SaveAsync(new SeoSetting { RoutePath = "/", CanonicalPath = "https://evil.example/" }, default));
        await seo.DeleteAsync(exact.Id, default); await seo.DeleteAsync(parent.Id, default);
    }

    [Fact]
    public async Task Analytics_stores_only_daily_counts_and_rejects_sensitive_or_unknown_dimensions()
    {
        using var http = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var analytics = scope.ServiceProvider.GetRequiredService<IPublicAnalyticsService>();
        await analytics.RecordAsync("course", "page_view", default);
        await analytics.RecordAsync("course", "page_view", default);
        await analytics.RecordAsync("placement-request", "placement_request_completed", default);
        await analytics.RecordAsync("contact", "contact_request_completed", default);
        await Assert.ThrowsAsync<ArgumentException>(() => analytics.RecordAsync("student@example.com", "page_view", default));
        await Assert.ThrowsAsync<ArgumentException>(() => analytics.RecordAsync("course", "payment_token", default));
        await Assert.ThrowsAsync<ArgumentException>(() => analytics.RecordAsync("home", "placement_request_completed", default));
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Set<PublicAnalyticsCounter>().AnyAsync(x => x.PageKind == "course" && x.Count >= 2));
        var report = JsonSerializer.Serialize(await analytics.SummaryAsync(30, default));
        Assert.DoesNotContain("student@", report); Assert.DoesNotContain("Author", report); Assert.DoesNotContain("IpAddress", report);
    }
}
