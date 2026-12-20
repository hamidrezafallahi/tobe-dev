using Api.AgentInterface;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using OpenIddict.Validation.AspNetCore;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class AdministrativeSeoMcpTests(InstituteApiFactory factory) : IClassFixture<InstituteApiFactory>
{
    [Fact]
    public async Task Sdk_lists_seven_reports_calls_inventory_and_denies_cached_tool_after_revocation()
    {
        using var rest = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["AgentInterface:PublicOrigin"] = "https://localhost/",
            ["AgentInterface:ServiceEnabled"] = "true",
            ["AgentInterface:AdministrativeSeoClients:workload-fixture"] = "true",
            ["AgentInterface:AdministrativeSeoProbeClients:workload-fixture"] = "true",
            ["AgentInterface:AdministrativeAnalyticsClients:workload-fixture"] = "true"
        });
        // Token/resource/current-grant enforcement is covered independently by the OAuth suites.
        builder.Services.AddSingleton(scope.ServiceProvider.GetRequiredService<ISeoOpsService>());
        builder.Services.AddSingleton(scope.ServiceProvider.GetRequiredService<IPublicAnalyticsService>());
        builder.Services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, ContentAuthoringFixtureAuth>(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme, _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy(McpResourceBoundary.WorkloadPolicy, p => p.RequireAuthenticatedUser()));
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment, workloadReady: true));
        await using var app = builder.Build();
        AgentInterfaceHosting.UseTransportGuard(app, workloadReady: true);
        app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        AgentInterfaceHosting.MapWorkload(app);
        await app.StartAsync();
        using var http = app.GetTestClient();
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new()
        { Endpoint = new Uri("https://localhost/mcp/service"), Name = "seo-fixture" }, http));
        var tools = await client.ListToolsAsync();
        Assert.Equal(7, tools.Count);
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations!.ReadOnlyHint));
        var report = await client.CallToolAsync("get_admin_seo_inventory", new Dictionary<string, object?>());
        Assert.NotEqual(true, report.IsError);
        builder.Configuration["AgentInterface:AdministrativeSeoProbeClients:workload-fixture"] = "false";
        Assert.DoesNotContain(await client.ListToolsAsync(), t => t.Name == "check_admin_seo_health");
        builder.Configuration["AgentInterface:AdministrativeSeoClients:workload-fixture"] = "false";
        Assert.Empty(await client.ListToolsAsync());
        await Assert.ThrowsAsync<ModelContextProtocol.McpProtocolException>(async () =>
            await client.CallToolAsync("get_admin_seo_inventory", new Dictionary<string, object?>()));
    }
}
