using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.Client;
using Npgsql;
using OpenIddict.Abstractions;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace LanguageInstitute.Tests;

public sealed class McpOAuthPostgresFactAttribute : FactAttribute
{
    public McpOAuthPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("B_MCP_OAUTH_TEST_CONNECTION")))
            Skip = "Requires explicit disposable loopback PostgreSQL.";
    }
}

[Collection("MCP OAuth PostgreSQL")]
public sealed class McpOAuthTests
{
    [Fact]
    public void Identity_database_must_be_separate_and_production_is_denied()
    {
        Assert.Throws<InvalidOperationException>(() => McpIdentityDbContext.RequireSeparateDatabase(
            "Host=localhost;Database=school", "Host=localhost;Database=school"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["McpIdentity:Enabled"] = "true", ["AgentInterface:ServiceEnabled"] = "true",
            ["AgentInterface:ProductionEnabled"] = "true"
        }).Build();
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => McpOAuthHosting.AddWorkload(services, config, builder.Environment));
        Assert.Empty(services);

        var opted = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["McpIdentity:Enabled"] = "true", ["AgentInterface:ServiceEnabled"] = "true",
            ["AgentInterface:ProductionEnabled"] = "true", ["McpIdentity:ProductionEnabled"] = "true",
            ["AgentInterface:PublicOrigin"] = "https://localhost/",
            ["McpIdentity:Issuer"] = "https://localhost/api/mcp-identity/",
            ["ConnectionStrings:McpIdentity"] = "Host=localhost;Database=mcp_identity",
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=school"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => McpOAuthHosting.AddWorkload(new ServiceCollection(), opted, builder.Environment));
    }

    [McpOAuthPostgresFact]
    public async Task Real_workload_oauth_migration_token_resource_sdk_and_revocation()
    {
        var connection = Environment.GetEnvironmentVariable("B_MCP_OAUTH_TEST_CONNECTION")!;
        var parsed = new NpgsqlConnectionStringBuilder(connection);
        Assert.Contains(parsed.Host, new[] { "127.0.0.1", "localhost" });
        Assert.Equal("tobe_mcp_identity_ci", parsed.Database);
        var id = "workload-" + Guid.NewGuid().ToString("N");
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        const string resource = "https://localhost/mcp/service";
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["McpIdentity:Enabled"] = "true", ["AgentInterface:ServiceEnabled"] = "true",
            ["AgentInterface:Enabled"] = "true", ["AgentInterface:PublicOrigin"] = "https://localhost/",
            ["McpIdentity:Issuer"] = "https://localhost/api/mcp-identity/",
            ["ConnectionStrings:McpIdentity"] = connection,
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused_school_ci",
            [$"McpIdentity:WorkloadClients:{id}"] = "true"
        });
        var humanKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
        builder.Services.AddAuthentication("Bearer").AddJwtBearer(o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = "web-test", ValidateAudience = true, ValidAudience = "web-test",
                ValidateLifetime = true, ClockSkew = TimeSpan.Zero, ValidateIssuerSigningKey = true,
                IssuerSigningKey = humanKey
            };
        });
        Assert.True(McpOAuthHosting.AddWorkload(builder.Services, builder.Configuration, builder.Environment));
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment, true));
        await using var app = builder.Build();
        McpOAuthHosting.UseIssuerGuard(app);
        AgentInterfaceHosting.UseTransportGuard(app, true);
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        McpOAuthHosting.MapEndpoints(app);
        AgentInterfaceHosting.MapPublic(app);
        AgentInterfaceHosting.MapWorkload(app);
        app.MapGet("/web-test", () => "human").RequireAuthorization();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<McpIdentityDbContext>();
            Assert.False(db.Database.HasPendingModelChanges());
            await db.Database.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            await manager.CreateAsync(WorkloadClients.Descriptor(id, secret,
                [AgentScopes.ArticlesRead, AgentScopes.VocabularyDraftWrite, AgentScopes.GrammarDraftWrite], resource));
        }
        await app.StartAsync();
        using var http = app.GetTestClient();
        http.BaseAddress = new Uri("https://localhost/");
        async Task<HttpResponseMessage> Exchange(string? target = resource, string scopes = AgentScopes.ArticlesRead, string? credential = null)
        {
            var fields = new Dictionary<string, string> { ["grant_type"] = "client_credentials",
                ["client_id"] = id, ["client_secret"] = credential ?? secret, ["scope"] = scopes };
            if (target is not null) fields["resource"] = target;
            using var form = new FormUrlEncodedContent(fields);
            return await http.PostAsync(McpOAuthHosting.TokenPath, form);
        }
        async Task<HttpResponseMessage> Raw(string path, string? token = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, path);
            req.Headers.Accept.ParseAdd("application/json, text/event-stream");
            req.Headers.Add("MCP-Protocol-Version", "2025-11-25");
            if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}", Encoding.UTF8, "application/json");
            return await http.SendAsync(req);
        }

        using var metadata = await http.GetAsync(McpResourceBoundary.WorkloadMetadataPath);
        Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);
        using var meta = JsonDocument.Parse(await metadata.Content.ReadAsStringAsync());
        Assert.Equal(resource, meta.RootElement.GetProperty("resource").GetString());
        Assert.Equal("https://localhost/api/mcp-identity/", meta.RootElement.GetProperty("authorization_servers")[0].GetString());
        using var discovery = await http.GetAsync(McpOAuthHosting.AuthorizationServerMetadataPath);
        Assert.Equal(HttpStatusCode.OK, discovery.StatusCode);
        using var discoveryJson = JsonDocument.Parse(await discovery.Content.ReadAsStringAsync());
        Assert.Equal("https://localhost/api/mcp-identity/token", discoveryJson.RootElement.GetProperty("token_endpoint").GetString());

        using var anonymous = await Raw("/mcp/service");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Contains("resource_metadata", string.Join(",", anonymous.Headers.WwwAuthenticate));
        using var wrong = await Exchange("https://localhost/mcp/user");
        Assert.False(wrong.IsSuccessStatusCode);
        using var omitted = await Exchange(null);
        Assert.False(omitted.IsSuccessStatusCode);
        using var invalidSecret = await Exchange(credential: "not-the-secret");
        Assert.False(invalidSecret.IsSuccessStatusCode);
        using var ungranted = await Exchange(scopes: AgentScopes.ArticlesRead + " " + AgentScopes.ArticlesPublish);
        Assert.False(ungranted.IsSuccessStatusCode);
        Assert.Contains(AgentScopes.VocabularyDraftWrite, meta.RootElement.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()));
        Assert.Contains(AgentScopes.GrammarDraftWrite, meta.RootElement.GetProperty("scopes_supported").EnumerateArray().Select(s => s.GetString()));
        using var good = await Exchange();
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        using var json = JsonDocument.Parse(await good.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("access_token").GetString()!;
        Assert.InRange(json.RootElement.GetProperty("expires_in").GetInt64(), 1L, 300L);
        Assert.False(json.RootElement.TryGetProperty("refresh_token", out _));
        // Round-trip the persisted token in a fresh store scope. OpenIddict must read the
        // UTC wall-clock values correctly under Tobe's existing legacy timestamp mode.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var tokens = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
            var application = (await applications.FindByClientIdAsync(id))!;
            var applicationId = (await applications.GetIdAsync(application))!;
            var persisted = new List<object>();
            await foreach (var item in tokens.FindByApplicationIdAsync(applicationId))
                persisted.Add(item);
            var entry = Assert.Single(persisted);
            var created = await tokens.GetCreationDateAsync(entry);
            var expires = await tokens.GetExpirationDateAsync(entry);
            Assert.NotNull(created);
            Assert.NotNull(expires);
            Assert.Equal(TimeSpan.Zero, created.Value.Offset);
            Assert.Equal(TimeSpan.Zero, expires.Value.Offset);
            Assert.InRange(created.Value, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddSeconds(5));
            Assert.InRange(expires.Value - created.Value, TimeSpan.FromSeconds(299), TimeSpan.FromSeconds(301));
        }
        using var authoring = await Exchange(scopes: string.Join(" ", AgentScopes.ArticlesRead,
            AgentScopes.VocabularyDraftWrite, AgentScopes.GrammarDraftWrite));
        Assert.Equal(HttpStatusCode.OK, authoring.StatusCode);
        using var publicDenied = await Raw("/mcp", token);
        Assert.Equal(HttpStatusCode.Forbidden, publicDenied.StatusCode);
        using var userDenied = await Raw("/mcp/user", token);
        Assert.Equal(HttpStatusCode.NotFound, userDenied.StatusCode);
        var human = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("web-test", "web-test",
            [new Claim(ClaimTypes.NameIdentifier, "1")], expires: DateTime.UtcNow.AddMinutes(2),
            signingCredentials: new SigningCredentials(humanKey, SecurityAlgorithms.HmacSha256)));
        using var humanDenied = await Raw("/mcp/service", human);
        Assert.Equal(HttpStatusCode.Unauthorized, humanDenied.StatusCode);
        using var webRequest = new HttpRequestMessage(HttpMethod.Get, "/web-test");
        webRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var webDenied = await http.SendAsync(webRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, webDenied.StatusCode);
        using var sdkHttp = app.GetTestClient();
        sdkHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(
            new() { Endpoint = new Uri(resource), Name = "workload-foundation" }, sdkHttp));
        // No content or educational business capability is exposed yet.
        Assert.Empty(await client.ListToolsAsync());
        // Feature activation changes only scope-authorized discovery; read-only token never discovers writes.
        builder.Configuration["AgentInterface:StudioArticlesEnabled"] = "true";
        Assert.Equal(new[] { "content_health", "get_operation_status" },
            (await client.ListToolsAsync()).Select(t => t.Name).Order().ToArray());
        builder.Configuration[$"StudioArticles:RevisionClients:{id}"] = "true";
        builder.Configuration[$"StudioArticles:LifecycleClients:{id}"] = "true";
        builder.Configuration["StudioArticles:PublishEnabled"] = "true";
        Assert.Equal(new[] { "content_health", "get_operation_status", "get_owned_article_status" },
            (await client.ListToolsAsync()).Select(t => t.Name).Order().ToArray());
        builder.Configuration[$"StudioArticles:RevisionClients:{id}"] = "false";
        Assert.Equal(new[] { "content_health", "get_operation_status" },
            (await client.ListToolsAsync()).Select(t => t.Name).Order().ToArray());
        builder.Configuration["AgentInterface:StudioArticlesEnabled"] = "false";
        Assert.Empty(await client.ListToolsAsync());

        builder.Configuration[$"McpIdentity:WorkloadClients:{id}"] = "false";
        using var markerDenied = await Raw("/mcp/service", token);
        Assert.Equal(HttpStatusCode.Forbidden, markerDenied.StatusCode);
        builder.Configuration[$"McpIdentity:WorkloadClients:{id}"] = "true";
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var tokens = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
            var existing = (await manager.FindByClientIdAsync(id))!;
            var descriptor = new OpenIddictApplicationDescriptor();
            await manager.PopulateAsync(descriptor, existing);
            descriptor.Permissions.Clear();
            await manager.UpdateAsync(existing, descriptor);
            await tokens.RevokeByApplicationIdAsync((await manager.GetIdAsync(existing))!);
        }
        using var revoked = await Raw("/mcp/service", token);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        using var revokedExchange = await Exchange();
        Assert.False(revokedExchange.IsSuccessStatusCode);
    }
}
