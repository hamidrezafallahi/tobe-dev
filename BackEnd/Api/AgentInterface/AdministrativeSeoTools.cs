using System.ComponentModel;
using System.Text.Json;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

/// <summary>Separate administrative allowlists, workload policy and articles.read are all required.</summary>
public static class AdministrativeSeoTools
{
    private static readonly (string Method, string Kind)[] Tools = [
        (nameof(Inventory), "inventory"), (nameof(Metadata), "metadata"), (nameof(Refresh), "refresh"),
        (nameof(Links), "links"), (nameof(Settings), "settings"), (nameof(Health), "health"), (nameof(Analytics), "analytics") ];

    public static bool Allowed(IConfiguration config, string? client, string kind) =>
        WorkloadClients.IsValidId(client) && config.GetValue<bool>("AgentInterface:ServiceEnabled") &&
        config.GetValue<bool>($"AgentInterface:AdministrativeSeoClients:{client}") &&
        (kind != "health" || config.GetValue<bool>($"AgentInterface:AdministrativeSeoProbeClients:{client}")) &&
        (kind != "analytics" || config.GetValue<bool>($"AgentInterface:AdministrativeAnalyticsClients:{client}"));

    private static async Task<string?> Client(HttpContext http, string kind)
    {
        if (http.Request.Path != McpResourceBoundary.WorkloadPath) return null;
        var auth = await http.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal is not { } user || !user.HasScope(AgentScopes.ArticlesRead)) return null;
        if (!(await http.RequestServices.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(user, http, McpResourceBoundary.WorkloadPolicy)).Succeeded) return null;
        var client = user.GetClaim(Claims.Subject);
        return Allowed(http.RequestServices.GetRequiredService<IConfiguration>(), client, kind) ? client : null;
    }

    public static async Task AddAuthorizedTools(HttpContext http, McpServerPrimitiveCollection<McpServerTool> tools)
    {
        foreach (var (method, kind) in Tools)
            if (await Client(http, kind) is not null)
                tools.Add(McpServerTool.Create(typeof(AdministrativeSeoTools).GetMethod(method)!, target: null,
                    options: new() { Services = http.RequestServices }));
    }

    private static CallToolResult Result(object data, bool error = false)
    {
        var payload = JsonSerializer.SerializeToElement(data, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return new() { IsError = error, StructuredContent = payload, Content = [new TextContentBlock { Text = payload.GetRawText() }] };
    }
    private static async Task<CallToolResult> Report(IServiceProvider services, string kind, int take, int staleDays, int articleId, int days, CancellationToken ct)
    {
        var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext;
        if (http is null || await Client(http, kind) is not { } client) return Result(new { error = "forbidden" }, true);
        if (take is < 1 or > 30 || staleDays is < 7 or > 730 || days is < 1 or > 90) return Result(new { error = "invalid_input" }, true);
        var data = kind == "analytics" ? await services.GetRequiredService<IPublicAnalyticsService>().SummaryAsync(days, ct)
            : await services.GetRequiredService<ISeoOpsService>().ReportAsync(kind, take, staleDays, articleId, ct);
        // Recheck identity, grants and operator revocation after database/probe work.
        if (await Client(http, kind) != client) return Result(new { error = "forbidden" }, true);
        if (data is null) return Result(new { error = "not_found" }, true);
        if (JsonSerializer.SerializeToUtf8Bytes(data).Length > 64 * 1024) return Result(new { error = "report_limit" }, true);
        return Result(new { data });
    }

    [McpServerTool(Name = "get_admin_seo_inventory", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Public educational inventory counts and pending IndexNow count. Separate administrative grant required.")]
    public static Task<CallToolResult> Inventory(IServiceProvider services, CancellationToken cancellationToken) => Report(services, "inventory", 20, 90, 0, 30, cancellationToken);

    [McpServerTool(Name = "audit_article_metadata", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Audit metadata of published articles. Up to 30. No drafts or automatic changes.")]
    public static Task<CallToolResult> Metadata(IServiceProvider services, CancellationToken cancellationToken, int take = 20) => Report(services, "metadata", take, 90, 0, 30, cancellationToken);

    [McpServerTool(Name = "list_article_refresh_candidates", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("List stale published educational articles, 7–730 days, up to 30.")]
    public static Task<CallToolResult> Refresh(IServiceProvider services, CancellationToken cancellationToken, int staleDays = 90, int take = 20) => Report(services, "refresh", take, staleDays, 0, 30, cancellationToken);

    [McpServerTool(Name = "suggest_article_internal_links", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Suggest public articles sharing tags and educational courses. Never edits content.")]
    public static Task<CallToolResult> Links(IServiceProvider services, int articleId, CancellationToken cancellationToken, int take = 8) => Report(services, "links", take, 90, articleId, 30, cancellationToken);

    [McpServerTool(Name = "list_admin_seo_settings", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Read bounded administrative canonical, robots and bilingual metadata rules. No configuration edits.")]
    public static Task<CallToolResult> Settings(IServiceProvider services, CancellationToken cancellationToken, int take = 20) => Report(services, "settings", take, 90, 0, 30, cancellationToken);

    [McpServerTool(Name = "check_admin_seo_health", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Check fixed canonical production endpoints only. Requires separate probe grant. No caller-supplied URLs.")]
    public static Task<CallToolResult> Health(IServiceProvider services, CancellationToken cancellationToken) => Report(services, "health", 20, 90, 0, 30, cancellationToken);

    [McpServerTool(Name = "get_admin_analytics_summary", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Anonymous daily education page counters and conversion totals, 1–90 days. Separate analytics grant; no visitor records.")]
    public static Task<CallToolResult> Analytics(IServiceProvider services, CancellationToken cancellationToken, int days = 30) => Report(services, "analytics", 20, 90, 0, days, cancellationToken);
}
