using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using System.Threading.RateLimiting;

namespace Api.AgentInterface;

public static class AgentInterfaceHosting
{
    private const string Path = "/mcp";
    private const string Policy = "public-mcp";

    public static bool AddPublic(IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        if (!config.GetValue<bool>("AgentInterface:Enabled")) return false;
        if (!env.IsDevelopment() && !env.IsStaging() &&
            !(env.IsProduction() && config.GetValue<bool>("AgentInterface:ProductionEnabled")))
            throw new InvalidOperationException("MCP requires Development/Staging or explicit Production opt-in.");
        _ = ExpectedOrigin(config);
        // Independent, bounded endpoint budget even when the ordinary REST limiter is disabled.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, _ => RateLimitPartition.GetFixedWindowLimiter("public-mcp",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
                }));
        });
        services.AddMcpServer().WithHttpTransport(o =>
        {
            o.SessionMode = HttpServerSessionMode.Stateless;
            o.ConfigureSessionOptions = async (http, options, ct) =>
            {
                var tools = new McpServerPrimitiveCollection<McpServerTool>();
                if (http.Request.Path.Value == Path)
                {
                    foreach (var name in new[] { nameof(PublicContentTools.SearchVocabulary),
                        nameof(PublicContentTools.GetContentLanguage), nameof(PublicContentTools.GetArticle) })
                        tools.Add(McpServerTool.Create(typeof(PublicContentTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                    foreach (var name in new[] { nameof(PublicDiscoveryTools.SearchArticles),
                        nameof(PublicDiscoveryTools.ListGrammarLessons), nameof(PublicDiscoveryTools.GetGrammarLesson),
                        nameof(PublicDiscoveryTools.ListContentLanguages) })
                        tools.Add(McpServerTool.Create(typeof(PublicDiscoveryTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                    foreach (var name in new[] { nameof(PublicSiteTools.ListFaqs), nameof(PublicSiteTools.GetCurrentAnnouncement),
                        nameof(PublicSiteTools.ListTeachers), nameof(PublicSiteTools.GetTeacher), nameof(PublicSiteTools.ListLibrary) })
                        tools.Add(McpServerTool.Create(typeof(PublicSiteTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                }
                options.ToolCollection = tools;
                await Task.CompletedTask;
            };
        });
        return true;
    }

    private static Uri ExpectedOrigin(IConfiguration config)
    {
        if (!Uri.TryCreate(config["AgentInterface:PublicOrigin"], UriKind.Absolute, out var uri) ||
            uri.Scheme != "https" || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("AgentInterface:PublicOrigin must be an HTTPS origin.");
        return uri;
    }

    public static void UseTransportGuard(WebApplication app)
    {
        var expected = ExpectedOrigin(app.Configuration);
        app.Use(async (http, next) =>
        {
            if (http.Request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase))
            {
                // No protected resource, alternate path, browser-origin or bearer-auth transport in this slice.
                if (http.Request.Path.Value != Path) { http.Response.StatusCode = 404; return; }
                if (!http.Request.IsHttps ||
                    !string.Equals(http.Request.Host.Host, expected.Host, StringComparison.OrdinalIgnoreCase) ||
                    (http.Request.Host.Port ?? 443) != expected.Port ||
                    http.Request.Headers.ContainsKey("Origin") || http.Request.Headers.ContainsKey("Authorization"))
                {
                    http.Response.StatusCode = 403;
                    return;
                }
                const int maxBytes = 32768;
                var size = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (size is { IsReadOnly: false }) size.MaxRequestBodySize = maxBytes;
                if (http.Request.ContentLength > maxBytes)
                {
                    http.Response.StatusCode = 413;
                    return;
                }
                http.Response.Headers.CacheControl = "no-store";
            }
            await next(http);
        });
    }

    public static void MapPublic(WebApplication app) =>
        app.MapMcp(Path).AllowAnonymous().RequireRateLimiting(Policy);
}
