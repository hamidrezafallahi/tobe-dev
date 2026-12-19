using Api.AgentInterface;
using Common;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Vocabulary;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using System.Net;
using System.Text.Json;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class PublicMcpTests
{
    [Fact]
    public void Disabled_registers_nothing()
    {
        var services = new ServiceCollection();
        Assert.False(AgentInterfaceHosting.AddPublic(services, new ConfigurationBuilder().Build(), null!));
        Assert.Empty(services);
    }

    [Theory]
    [InlineData("Production", false, false)]
    [InlineData("Production", true, true)]
    [InlineData("Unknown", true, false)]
    [InlineData("Development", false, true)]
    public void Activation_gate(string environment, bool optIn, bool accepted)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:Enabled"] = "true",
            ["AgentInterface:ProductionEnabled"] = optIn.ToString(),
            ["AgentInterface:PublicOrigin"] = "https://localhost/"
        });
        if (accepted)
            Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment));
        else
            Assert.Throws<InvalidOperationException>(() => AgentInterfaceHosting.AddPublic(
                builder.Services, builder.Configuration, builder.Environment));
    }

    [Fact]
    public async Task Discovery_and_call_use_official_protocol_and_only_public_vocabulary()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AgentInterface:Enabled"] = "true",
            ["AgentInterface:PublicOrigin"] = "https://localhost/"
        });
        builder.Services.AddMediatR(o =>
        {
            o.TypeEvaluator = type => type == typeof(PublicMcpVocabularyFixture);
            o.RegisterServicesFromAssemblyContaining<PublicMcpTests>();
        });
        Assert.True(AgentInterfaceHosting.AddPublic(builder.Services, builder.Configuration, builder.Environment));
        await using var app = builder.Build();
        AgentInterfaceHosting.UseTransportGuard(app);
        app.UseRateLimiter();
        AgentInterfaceHosting.MapPublic(app);
        await app.StartAsync();
        using var http = app.GetTestClient();
        http.BaseAddress = new Uri("https://localhost/");
        using var denied = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        denied.Headers.Add("Origin", "https://unexpected.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(denied)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync("http://localhost/mcp", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync("https://unexpected.example/mcp", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/mcp/service", null)).StatusCode);
        using var oversized = new StringContent(new string('x', 32769));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PostAsync("/mcp", oversized)).StatusCode);
        var transport = new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), Name = "Tobe-CI" }, http);
        await using var client = await McpClient.CreateAsync(transport);
        var tools = await client.ListToolsAsync();
        Assert.Equal(new[] { "get_article", "get_content_authoring_schema", "get_content_language", "get_current_announcement", "get_grammar_lesson", "get_teacher", "list_content_languages", "list_course_classes", "list_courses", "list_faqs", "list_grammar_lessons", "list_public_library", "list_teachers", "search_articles", "search_vocabulary" }, tools.Select(t => t.Name).Order().ToArray());
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint == true));
        var schemas = await client.CallToolAsync("get_content_authoring_schema", new Dictionary<string, object?>());
        Assert.NotEqual(true, schemas.IsError);
        var schemaJson = JsonSerializer.Serialize(schemas);
        Assert.Contains("create_article_draft", schemaJson);
        Assert.Contains("create_vocabulary_draft", schemaJson);
        Assert.Contains("create_grammar_draft", schemaJson);
        Assert.Contains("inputSchema", schemaJson);
        var result = await client.CallToolAsync("search_vocabulary", new Dictionary<string, object?> { ["query"] = "fixture", ["limit"] = 2 });
        Assert.NotEqual(true, result.IsError);
        var json = JsonSerializer.Serialize(result);
        Assert.Contains("public-fixture", json);
        Assert.DoesNotContain("private-draft-fixture", json);
        Assert.DoesNotContain("canEdit", json, StringComparison.OrdinalIgnoreCase);
        var invalid = await client.CallToolAsync("search_vocabulary", new Dictionary<string, object?> { ["limit"] = 21 });
        Assert.Contains("invalid", JsonSerializer.Serialize(invalid));
    }
}

public sealed class PublicMcpVocabularyFixture : IRequestHandler<GetVocabularyWordsQuery, ServiceResult<VocabularyListDto>>
{
    public Task<ServiceResult<VocabularyListDto>> Handle(GetVocabularyWordsQuery request, CancellationToken ct)
    {
        Assert.Null(request.CurrentUserId);
        Assert.False(request.DraftsOnly);
        Assert.Equal(2, request.PageSize);
        return Task.FromResult(ServiceResult<VocabularyListDto>.Ok(new(
            [new(1, "public-fixture", "meaning", null, null, "A1"),
             new(2, "private-draft-fixture", "secret", null, null, "A1", IsPublished: false)],
            1, 1, 2, [])));
    }
}
