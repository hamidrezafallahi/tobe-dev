using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Capabilities.StudioArticles;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using System.Security.Claims;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioDraftRequest([property: JsonPropertyName("idempotency_key")] string? IdempotencyKey, ArticleDraftInput? Input);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioPublishRequest([property: JsonPropertyName("idempotency_key")] string? IdempotencyKey,
    [property: JsonPropertyName("article_id")] int ArticleId, ArticleRevisionInput? Input);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioOperationRequest([property: JsonPropertyName("operation_key")] string? OperationKey);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioOwnedArticleRequest([property: JsonPropertyName("article_id")] int ArticleId);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioRevisionRequest([property: JsonPropertyName("idempotency_key")] string? IdempotencyKey,
    [property: JsonPropertyName("base_article_id")] int BaseArticleId,
    [property: JsonPropertyName("base_revision")] int BaseRevision,
    [property: JsonPropertyName("base_snapshot_hash")] string? BaseSnapshotHash, ArticleDraftInput? Input);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StudioLifecyclePublishRequest([property: JsonPropertyName("idempotency_key")] string? IdempotencyKey,
    [property: JsonPropertyName("article_id")] int ArticleId, ArticleRevisionInput? Input,
    [property: JsonPropertyName("replaced_article_id")] int? ReplacedArticleId = null,
    [property: JsonPropertyName("live_snapshot_hash")] string? LiveSnapshotHash = null,
    [property: JsonPropertyName("live_version")] string? LiveVersion = null);
public sealed record StudioArticleResult(string Profile, [property: JsonPropertyName("status_code")] int StatusCode,
    JsonElement Payload, [property: JsonPropertyName("client_id")] string? ClientId, string? Resource);

public static class StudioArticleTools
{
    internal const string Feature = StudioArticleHandler.Feature;
    public const string Profile = "content-article-mcp-v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false, NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 32,
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
    };
    private static readonly (string Method, string Scope)[] Allowed =
    [
        (nameof(Health), AgentScopes.ArticlesRead), (nameof(Draft), AgentScopes.ArticlesDraftWrite),
        (nameof(Publish), AgentScopes.ArticlesPublish), (nameof(Operation), AgentScopes.ArticlesRead)
    ];
    private static async Task<ClaimsPrincipal?> Authorized(HttpContext? http, string scope)
    {
        if (http == null || http.Request.Path.Value != McpResourceBoundary.WorkloadPath ||
            !http.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>(Feature)) return null;
        var auth = await http.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal is not { } principal || !principal.HasScope(scope)) return null;
        var authz = http.RequestServices.GetRequiredService<IAuthorizationService>();
        return (await authz.AuthorizeAsync(principal, http, McpResourceBoundary.WorkloadPolicy)).Succeeded ? principal : null;
    }
    private static async Task<ClaimsPrincipal?> ExtendedAuthorized(HttpContext? http, string scope, bool lifecycle = false)
    {
        var actor = await Authorized(http, scope);
        if (actor?.GetClaim(Claims.Subject) is not { } client || http == null) return null;
        var cfg = http.RequestServices.GetRequiredService<IConfiguration>();
        if (!cfg.GetValue<bool>($"StudioArticles:RevisionClients:{client}") ||
            (lifecycle && (!cfg.GetValue<bool>($"StudioArticles:LifecycleClients:{client}") ||
                !cfg.GetValue<bool>("StudioArticles:PublishEnabled")))) return null;
        return actor;
    }
    public static async Task AddAuthorizedTools(HttpContext http, McpServerPrimitiveCollection<McpServerTool> tools)
    {
        foreach (var item in Allowed)
            if (await Authorized(http, item.Scope) != null)
                tools.Add(McpServerTool.Create(typeof(StudioArticleTools).GetMethod(item.Method)!, target: null,
                    options: new() { Services = http.RequestServices, SerializerOptions = Json }));
        void Add(string name) => tools.Add(McpServerTool.Create(typeof(StudioArticleTools).GetMethod(name)!, target: null,
            options: new() { Services = http.RequestServices, SerializerOptions = Json }));
        if (await ExtendedAuthorized(http, AgentScopes.ArticlesRead) != null) Add(nameof(OwnedStatus));
        if (await ExtendedAuthorized(http, AgentScopes.ArticlesDraftWrite) != null) Add(nameof(CreateRevision));
        if (await ExtendedAuthorized(http, AgentScopes.ArticlesPublish, true) != null)
        {
            Add(nameof(PreviewPublication));
            Add(nameof(PublishRevision));
        }
    }
    private static HttpContext? Http(IServiceProvider services) => services.GetRequiredService<IHttpContextAccessor>().HttpContext;
    private static string Resource(HttpContext http) => McpResourceBoundary.Resource(http.RequestServices.GetRequiredService<IConfiguration>(), McpResourceKind.Workload);
    private static CallToolResult Result(ArticleOutcome outcome, ClaimsPrincipal? user = null, HttpContext? http = null)
    {
        var envelope = JsonSerializer.SerializeToElement(new StudioArticleResult(Profile, outcome.StatusCode,
            JsonSerializer.SerializeToElement(outcome.Payload, Json), user?.GetClaim(Claims.Subject), http == null ? null : Resource(http)), Json);
        return new CallToolResult { IsError = outcome.StatusCode >= 400, StructuredContent = envelope,
            Content = [new TextContentBlock { Text = envelope.GetRawText() }] };
    }

    [McpServerTool(Name = "content_health", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Inspect authorized Studio article capability and approval readiness.")]
    public static async Task<CallToolResult> Health(IServiceProvider services, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await Authorized(http, AgentScopes.ArticlesRead);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        var scopes = actor.GetScopes().Where(AgentScopes.IsWorkloadScope).ToArray();
        return Result(await services.GetRequiredService<ISender>().Send(new GetStudioArticleHealth(actor.GetClaim(Claims.Subject)!, scopes), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "create_article_draft", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Create an unpublished article using an immutable idempotency key.")]
    public static async Task<CallToolResult> Draft(IServiceProvider services, StudioDraftRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await Authorized(http, AgentScopes.ArticlesDraftWrite);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        if (request?.Input == null || !ArticleValidation.Key(request.IdempotencyKey, "draft-"))
            return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new CreateStudioDraft(actor.GetClaim(Claims.Subject)!,
            request.IdempotencyKey!, request.Input), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "publish_article", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Publish the unchanged owned article only with independently signed destination-bound approval.")]
    public static async Task<CallToolResult> Publish(IServiceProvider services, StudioPublishRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await Authorized(http, AgentScopes.ArticlesPublish);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        var client = actor.GetClaim(Claims.Subject)!;
        if (request?.Input == null || request.ArticleId <= 0 || !ArticleValidation.Key(request.IdempotencyKey, "publish-") ||
            (request.Input.ClientId != null && request.Input.ClientId != client))
            return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new PublishStudioDraft(client, request.IdempotencyKey!,
            request.ArticleId, request.Input with { ClientId = client }, Resource(http!)), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "get_operation_status", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Reconcile an immutable draft or publish operation key belonging to the authenticated workload.")]
    public static async Task<CallToolResult> Operation(IServiceProvider services, StudioOperationRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await Authorized(http, AgentScopes.ArticlesRead);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        if (request?.OperationKey == null) return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new GetStudioArticleOperation(actor.GetClaim(Claims.Subject)!,
            request.OperationKey), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "get_owned_article_status", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Inspect an owned article revision receipt. Requires explicit revision profile opt-in.")]
    public static async Task<CallToolResult> OwnedStatus(IServiceProvider services, StudioOwnedArticleRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await ExtendedAuthorized(http, AgentScopes.ArticlesRead);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        if (request?.ArticleId is not > 0) return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new GetOwnedStudioArticle(actor.GetClaim(Claims.Subject)!,
            request.ArticleId), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "create_owned_article_revision", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Create a new immutable draft revision of an unchanged owned article, with a distinct staging slug.")]
    public static async Task<CallToolResult> CreateRevision(IServiceProvider services, StudioRevisionRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await ExtendedAuthorized(http, AgentScopes.ArticlesDraftWrite);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        if (request?.Input == null || request.BaseArticleId <= 0 || request.BaseRevision <= 0 ||
            !ArticleValidation.Key(request.IdempotencyKey, "revision-") || !ArticleValidation.Hash(request.BaseSnapshotHash))
            return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new CreateOwnedStudioRevision(actor.GetClaim(Claims.Subject)!,
            request.IdempotencyKey!, request.BaseArticleId, request.BaseRevision, request.BaseSnapshotHash!, request.Input), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "preview_owned_article_publication", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Preview the exact destination and live revision binding before independent approval.")]
    public static async Task<CallToolResult> PreviewPublication(IServiceProvider services, StudioOwnedArticleRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await ExtendedAuthorized(http, AgentScopes.ArticlesPublish, true);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        if (request?.ArticleId is not > 0) return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new PreviewOwnedStudioPublication(actor.GetClaim(Claims.Subject)!,
            request.ArticleId), cancellationToken), actor, http);
    }

    [McpServerTool(Name = "publish_owned_article_revision", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(StudioArticleResult))]
    [Description("Publish a managed revision using a signed current lifecycle plan. Existing live URL is transferred atomically.")]
    public static async Task<CallToolResult> PublishRevision(IServiceProvider services, StudioLifecyclePublishRequest request, CancellationToken cancellationToken)
    {
        var http = Http(services);
        var actor = await ExtendedAuthorized(http, AgentScopes.ArticlesPublish, true);
        if (actor == null) return Result(ArticleOutcome.Error(403, "scope_denied"));
        var client = actor.GetClaim(Claims.Subject)!;
        if (request?.Input == null || request.ArticleId <= 0 || !ArticleValidation.Key(request.IdempotencyKey, "replace-") ||
            (request.Input.ClientId != null && request.Input.ClientId != client))
            return Result(ArticleOutcome.Error(422, "invalid_mcp_input"), actor, http);
        return Result(await services.GetRequiredService<ISender>().Send(new PublishOwnedStudioRevision(client,
            request.IdempotencyKey!, request.ArticleId, request.Input with { ClientId = client }, Resource(http!),
            request.ReplacedArticleId, request.LiveSnapshotHash, request.LiveVersion), cancellationToken), actor, http);
    }
}
