using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Common;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Features.Grammar;
using LanguageInstitute.Application.Features.Vocabulary;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record VocabularyDraftInput(string Word, string Meaning, string? Ipa = null,
    string? Example = null, string? Level = null, string? PartOfSpeech = null, int? LanguageId = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GrammarDraftInput(string Title, string Slug, string Summary, string Level,
    string ContentMd, int? LanguageId = null, int? RelatedCourseId = null);

/// <summary>OAuth workload-only adapters to the existing authoring commands. No anonymous writes or publication.</summary>
public static class ContentAuthoringTools
{
    public const string Feature = "AgentInterface:ContentAuthoringEnabled";
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
        MaxDepth = 32
    };

    private static async Task<int?> Actor(IServiceProvider services, string scope, CancellationToken ct)
    {
        var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext;
        var config = services.GetRequiredService<IConfiguration>();
        if (http?.Request.Path.Value != McpResourceBoundary.WorkloadPath || !config.GetValue<bool>(Feature)) return null;
        var auth = await http.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal is not { } principal || !principal.HasScope(scope)) return null;
        if (!(await services.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(principal, http, McpResourceBoundary.WorkloadPolicy)).Succeeded) return null;
        var client = principal.GetClaim(Claims.Subject);
        if (!WorkloadClients.IsValidId(client) || !int.TryParse(config[$"AgentInterface:ContentAuthors:{client}"], out var userId) || userId <= 0) return null;
        var user = await services.GetRequiredService<ISender>().Send(new ResolveAgentUser(userId), ct);
        return user?.PrimaryRole is "Teacher" or "Staff" or "Director" or "Developer" ? user.UserId : null;
    }

    public static async Task AddAuthorizedTools(HttpContext http, McpServerPrimitiveCollection<McpServerTool> tools)
    {
        foreach (var item in new[] { (nameof(CreateVocabularyDraft), AgentScopes.VocabularyDraftWrite),
            (nameof(CreateGrammarDraft), AgentScopes.GrammarDraftWrite) })
            if (await Actor(http.RequestServices, item.Item2, http.RequestAborted) != null)
                tools.Add(McpServerTool.Create(typeof(ContentAuthoringTools).GetMethod(item.Item1)!, target: null,
                    options: new() { Services = http.RequestServices, SerializerOptions = Json }));
    }

    private static CallToolResult Result(object payload, bool error)
    {
        var json = JsonSerializer.SerializeToElement(payload, Json);
        return new() { IsError = error, StructuredContent = json, Content = [new TextContentBlock { Text = json.GetRawText() }] };
    }

    [McpServerTool(Name = "create_vocabulary_draft", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Create an unpublished vocabulary word. Requires vocabulary.draft.write and an operator-mapped active content author. Existing word/language duplicates are rejected. Never publishes. Discover language IDs with list_content_languages on /mcp.")]
    public static async Task<CallToolResult> CreateVocabularyDraft(IServiceProvider services, VocabularyDraftInput input, CancellationToken cancellationToken)
    {
        var actor = await Actor(services, AgentScopes.VocabularyDraftWrite, cancellationToken);
        if (actor == null) return Result(new { error = "forbidden" }, true);
        if (input == null || string.IsNullOrWhiteSpace(input.Word) || string.IsNullOrWhiteSpace(input.Meaning) ||
            input.Word.Length > 200 || input.Meaning.Length > 2000 || input.Example?.Length > 4000)
            return Result(new { error = "invalid_input" }, true);
        var result = await services.GetRequiredService<ISender>().Send(new CreateVocabularyWordCommand(input.Word,
            input.Meaning, input.Ipa, input.Example, input.Level, actor.Value, input.PartOfSpeech, false, input.LanguageId), cancellationToken);
        return Result(result, !result.IsSuccess);
    }

    [McpServerTool(Name = "create_grammar_draft", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Create an unpublished grammar lesson with Markdown content and a unique slug. Requires grammar.draft.write and an operator-mapped active author. Never publishes. No HTML, PDF upload or practice answer data accepted. Discover existing language/course IDs via public MCP.")]
    public static async Task<CallToolResult> CreateGrammarDraft(IServiceProvider services, GrammarDraftInput input, CancellationToken cancellationToken)
    {
        var actor = await Actor(services, AgentScopes.GrammarDraftWrite, cancellationToken);
        if (actor == null) return Result(new { error = "forbidden" }, true);
        if (input == null || string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.Slug) ||
            string.IsNullOrWhiteSpace(input.Summary) || string.IsNullOrWhiteSpace(input.Level) || string.IsNullOrWhiteSpace(input.ContentMd) ||
            input.Title.Length > 200 || input.Slug.Length > 200 || input.Summary.Length > 4000 || input.ContentMd.Length > 60000)
            return Result(new { error = "invalid_input" }, true);
        var result = await services.GetRequiredService<ISender>().Send(new CreateGrammarLessonCommand(input.Title,
            input.Slug, input.Summary, input.Level, null, input.ContentMd, null, false, actor.Value,
            input.RelatedCourseId, LanguageId: input.LanguageId), cancellationToken);
        return Result(result, !result.IsSuccess);
    }
}
