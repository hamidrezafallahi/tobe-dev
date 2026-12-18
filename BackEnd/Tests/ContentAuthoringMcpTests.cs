using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Api.AgentInterface;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class ContentAuthoringMcpTests(InstituteApiFactory factory) : IClassFixture<InstituteApiFactory>
{
    [Fact]
    public async Task Sdk_discovery_requires_scope_and_active_author_and_commands_persist_only_drafts()
    {
        using var rest = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var role = await db.Users.Where(u => u.Role.Name == "Teacher").Select(u => u.RoleId).FirstAsync();
        var author = User.Create(null, "synthetic-hash", "MCP", "Author", role,
            phone: "+12025550129", username: "mcp." + Guid.NewGuid().ToString("N"), isForeignNational: true);
        author.SetMustChangePassword(false);
        db.Users.Add(author);
        await db.SaveChangesAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:PublicOrigin"] = "https://localhost/",
            [ContentAuthoringTools.Feature] = "true",
            ["AgentInterface:ContentAuthors:workload-fixture"] = author.Id.ToString()
        });
        // This fixture isolates tool admission/dispatch; real token/audience/revocation is covered by McpOAuthTests.
        builder.Services.AddSingleton(scope.ServiceProvider.GetRequiredService<ISender>());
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
        http.DefaultRequestHeaders.Add("X-Fixture-Scope", "write");
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new()
        { Endpoint = new Uri("https://localhost/mcp/service"), Name = "authoring-fixture" }, http));
        var tools = await client.ListToolsAsync();
        Assert.Equal(new[] { "create_grammar_draft", "create_vocabulary_draft" }, tools.Select(t => t.Name).Order().ToArray());
        Assert.All(tools, t => Assert.False(t.ProtocolTool.Annotations!.ReadOnlyHint));
        var marker = "mcp-" + Guid.NewGuid().ToString("N");
        var word = await client.CallToolAsync("create_vocabulary_draft", new Dictionary<string, object?>
        { ["input"] = new { word = marker, meaning = "meaning", level = "A1" } });
        Assert.NotEqual(true, word.IsError);
        var lesson = await client.CallToolAsync("create_grammar_draft", new Dictionary<string, object?>
        { ["input"] = new { title = marker, slug = marker, summary = "Summary", level = "A1", contentMd = "# Explanation\nExample." } });
        Assert.NotEqual(true, lesson.IsError);
        Assert.False((await db.VocabularyWords.AsNoTracking().SingleAsync(w => w.Word == marker)).IsPublished);
        Assert.False((await db.GrammarLessons.AsNoTracking().SingleAsync(g => g.Slug == marker)).IsPublished);
        var duplicate = await client.CallToolAsync("create_vocabulary_draft", new Dictionary<string, object?>
        { ["input"] = new { word = marker, meaning = "duplicate" } });
        Assert.True(duplicate.IsError);
        var invalid = await client.CallToolAsync("create_grammar_draft", new Dictionary<string, object?>
        { ["input"] = new { title = "", slug = marker + "-invalid", summary = "", level = "A1", contentMd = "" } });
        Assert.True(invalid.IsError);
        var injected = await client.CallToolAsync("create_vocabulary_draft", new Dictionary<string, object?>
        { ["input"] = new { word = marker + "-injected", meaning = "meaning", isPublished = true, currentUserId = 1 } });
        Assert.True(injected.IsError);
        Assert.False(await db.VocabularyWords.AnyAsync(w => w.Word == marker + "-injected"));

        http.DefaultRequestHeaders.Remove("X-Fixture-Scope");
        Assert.Empty(await client.ListToolsAsync());
        http.DefaultRequestHeaders.Add("X-Fixture-Scope", "write");
        builder.Configuration["AgentInterface:ContentAuthors:workload-fixture"] = "0";
        Assert.Empty(await client.ListToolsAsync());
        builder.Configuration["AgentInterface:ContentAuthors:workload-fixture"] = author.Id.ToString();
        author.SetMustChangePassword(true); await db.SaveChangesAsync();
        Assert.Empty(await client.ListToolsAsync());
        author.SetMustChangePassword(false); await db.SaveChangesAsync();
        builder.Configuration[ContentAuthoringTools.Feature] = "false";
        Assert.Empty(await client.ListToolsAsync());
    }

    [Fact]
    public void Public_schema_matches_argument_names_and_has_no_publish_or_actor_field()
    {
        var catalog = PublicDiscoveryTools.GetContentAuthoringSchema();
        var tools = catalog.GetProperty("tools").EnumerateArray().ToArray();
        Assert.Equal(3, tools.Length);
        Assert.True(tools[0].GetProperty("inputSchema").GetProperty("properties").TryGetProperty("request", out _));
        foreach (var tool in tools.Skip(1))
        {
            var schema = tool.GetProperty("inputSchema").GetProperty("properties").GetProperty("input").GetRawText();
            Assert.DoesNotContain("isPublished", schema);
            Assert.DoesNotContain("currentUserId", schema);
        }
    }
}

public sealed class ContentAuthoringFixtureAuth(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, "workload-fixture")], Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(Request.Headers["X-Fixture-Scope"] == "write"
            ? [AgentScopes.ArticlesRead, AgentScopes.VocabularyDraftWrite, AgentScopes.GrammarDraftWrite]
            : [AgentScopes.ArticlesRead]);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
