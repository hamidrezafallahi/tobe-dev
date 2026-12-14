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
public sealed record StudioArticleResult(string Profile, [property: JsonPropertyName("status_code")] int StatusCode,
    JsonElement Payload, [property: JsonPropertyName("client_id")] string? ClientId, string? Resource);

public static class StudioArticleTools
{
    internal const string Feature = StudioArticleHandler.Feature;
    public const string Profile = "content-article-mcp-v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false, NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 32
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
    public static async Task AddAuthorizedTools(HttpContext http, McpServerPrimitiveCollection<McpServerTool> tools)
    {
        foreach (var item in Allowed)
            if (await Authorized(http, item.Scope) != null)
                tools.Add(McpServerTool.Create(typeof(StudioArticleTools).GetMethod(item.Method)!, target: null,
                    options: new() { Services = http.RequestServices, SerializerOptions = Json }));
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
}
