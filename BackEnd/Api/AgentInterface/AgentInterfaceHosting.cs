using LanguageInstitute.Application.Capabilities.AgentIdentity;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using System.Threading.RateLimiting;

namespace Api.AgentInterface;

public static class AgentInterfaceHosting
{
    private const string Path = McpResourceBoundary.PublicPath;
    private const string Policy = "public-mcp";

    public static bool AddPublic(IServiceCollection services, IConfiguration config, IWebHostEnvironment env, bool workloadReady = false, bool delegatedReady = false)
    {
        McpResourceBoundary.RequireProtectedResourcesDisabled(config, workloadReady, delegatedReady);
        if (!config.GetValue<bool>("AgentInterface:Enabled") && !workloadReady) return false;
        if (!env.IsDevelopment() && !env.IsStaging() &&
            !(env.IsProduction() && config.GetValue<bool>("AgentInterface:ProductionEnabled")))
            throw new InvalidOperationException("MCP requires Development/Staging or explicit Production opt-in.");
        _ = McpResourceBoundary.RequireHttpsOrigin(config);
        // Independent, bounded endpoint budget even when the ordinary REST limiter is disabled.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, _ => RateLimitPartition.GetFixedWindowLimiter("public-mcp",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
                }));
            if (delegatedReady)
                options.AddPolicy("delegated-mcp", _ => RateLimitPartition.GetFixedWindowLimiter("delegated-mcp",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
            if (workloadReady)
                options.AddPolicy("workload-mcp", _ => RateLimitPartition.GetFixedWindowLimiter("workload-mcp",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0, AutoReplenishment = true }));
        });
        services.AddHttpContextAccessor();
        services.AddMcpServer().WithHttpTransport(o =>
        {
            o.SessionMode = HttpServerSessionMode.Stateless;
            o.ConfigureSessionOptions = async (http, options, ct) =>
            {
                var tools = new McpServerPrimitiveCollection<McpServerTool>();
                if (workloadReady && http.Request.Path.Value == McpResourceBoundary.WorkloadPath)
                {
                    await StudioArticleTools.AddAuthorizedTools(http, tools);
                    await ContentAuthoringTools.AddAuthorizedTools(http, tools);
                    await AdministrativeSeoTools.AddAuthorizedTools(http, tools);
                }
                if (http.Request.Path.Value == Path && config.GetValue<bool>("AgentInterface:Enabled"))
                {
                    foreach (var name in new[] { nameof(PublicContentTools.SearchVocabulary),
                        nameof(PublicContentTools.GetContentLanguage), nameof(PublicContentTools.GetArticle) })
                        tools.Add(McpServerTool.Create(typeof(PublicContentTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                    foreach (var name in new[] { nameof(PublicDiscoveryTools.SearchArticles),
                        nameof(PublicDiscoveryTools.ListGrammarLessons), nameof(PublicDiscoveryTools.GetGrammarLesson),
                        nameof(PublicDiscoveryTools.ListContentLanguages), nameof(PublicDiscoveryTools.GetContentAuthoringSchema) })
                        tools.Add(McpServerTool.Create(typeof(PublicDiscoveryTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                    foreach (var name in new[] { nameof(PublicSiteTools.ListFaqs), nameof(PublicSiteTools.GetCurrentAnnouncement),
                        nameof(PublicSiteTools.ListTeachers), nameof(PublicSiteTools.GetTeacher), nameof(PublicSiteTools.ListCourses), nameof(PublicSiteTools.ListCourseClasses), nameof(PublicSiteTools.ListLibrary) })
                        tools.Add(McpServerTool.Create(typeof(PublicSiteTools).GetMethod(name)!,
                            target: null, options: new() { Services = http.RequestServices }));
                }
                if (config.GetValue<bool>(PlacementEnrollmentTools.Feature))
                {
                    void AddPlacement(string name) => tools.Add(McpServerTool.Create(
                        typeof(PlacementEnrollmentTools).GetMethod(name)!, target: null,
                        options: new() { Services = http.RequestServices }));
                    if (http.Request.Path.Value == Path && config.GetValue<bool>("AgentInterface:Enabled"))
                    {
                        AddPlacement(nameof(PlacementEnrollmentTools.GetPlacementRequestHandoff));
                        AddPlacement(nameof(PlacementEnrollmentTools.PreviewEnrollment));
                    }
                    if (delegatedReady && PlacementEnrollmentTools.CanDiscover(http, AgentScopes.StudentPlacementRead))
                    {
                        AddPlacement(nameof(PlacementEnrollmentTools.ListPlacementOptions));
                        AddPlacement(nameof(PlacementEnrollmentTools.ListMyPlacementAttempts));
                    }
                    if (delegatedReady && PlacementEnrollmentTools.CanDiscover(http, AgentScopes.StudentClassesRead))
                    {
                        AddPlacement(nameof(PlacementEnrollmentTools.ListMyEnrollments));
                        AddPlacement(nameof(PlacementEnrollmentTools.ListMyWaitlist));
                    }
                }
                if (delegatedReady && config.GetValue<bool>(StudentPortalTools.Feature))
                {
                    void AddPortal(string name, string scope)
                    {
                        if (PlacementEnrollmentTools.CanDiscover(http, scope))
                            tools.Add(McpServerTool.Create(typeof(StudentPortalTools).GetMethod(name)!,
                                target: null, options: new() { Services = http.RequestServices }));
                    }
                    AddPortal(nameof(StudentPortalTools.GetProfile), AgentScopes.ProfileRead);
                    AddPortal(nameof(StudentPortalTools.ListSchedule), AgentScopes.StudentClassesRead);
                    AddPortal(nameof(StudentPortalTools.ListAssignments), AgentScopes.StudentAssignmentsRead);
                    AddPortal(nameof(StudentPortalTools.ListAttendance), AgentScopes.StudentProgressRead);
                    AddPortal(nameof(StudentPortalTools.GetProgress), AgentScopes.StudentProgressRead);
                    AddPortal(nameof(StudentPortalTools.ListInvoices), AgentScopes.StudentInvoicesRead);
                    AddPortal(nameof(StudentPortalTools.ListLibrary), AgentScopes.StudentClassesRead);
                    AddPortal(nameof(StudentPortalTools.ListLiveSessions), AgentScopes.StudentClassesRead);
                    AddPortal(nameof(StudentPortalTools.ListNotifications), AgentScopes.StudentNotificationsRead);
                }
                if (delegatedReady && config.GetValue<bool>(TeacherPortalTools.Feature))
                {
                    void AddTeacher(string name, string scope)
                    {
                        if (PlacementEnrollmentTools.CanDiscover(http, scope, "Teacher"))
                            tools.Add(McpServerTool.Create(typeof(TeacherPortalTools).GetMethod(name)!, target: null,
                                options: new() { Services = http.RequestServices }));
                    }
                    AddTeacher(nameof(TeacherPortalTools.GetProfile), AgentScopes.ProfileRead);
                    AddTeacher(nameof(TeacherPortalTools.ListClasses), AgentScopes.TeacherClassesRead);
                    AddTeacher(nameof(TeacherPortalTools.ListRoster), AgentScopes.TeacherClassesRead);
                    AddTeacher(nameof(TeacherPortalTools.ListSchedule), AgentScopes.TeacherClassesRead);
                    AddTeacher(nameof(TeacherPortalTools.ListLiveSessions), AgentScopes.TeacherClassesRead);
                    AddTeacher(nameof(TeacherPortalTools.ListAttendance), AgentScopes.TeacherAttendanceRead);
                    AddTeacher(nameof(TeacherPortalTools.ListAssignments), AgentScopes.TeacherAssignmentsRead);
                    AddTeacher(nameof(TeacherPortalTools.ListSubmissions), AgentScopes.TeacherAssignmentsRead);
                    AddTeacher(nameof(TeacherPortalTools.ListGradebook), AgentScopes.TeacherGradebookRead);
                }
                options.ToolCollection = tools;
                await Task.CompletedTask;
            };
        });
        return true;
    }

    public static void UseTransportGuard(WebApplication app, bool workloadReady = false, bool delegatedReady = false)
    {
        var expected = McpResourceBoundary.RequireHttpsOrigin(app.Configuration);
        var publicEnabled = app.Configuration.GetValue<bool>("AgentInterface:Enabled");
        app.Use(async (http, next) =>
        {
            var path = http.Request.Path.Value;
            var service = workloadReady && path == McpResourceBoundary.WorkloadPath;
            var metadata = workloadReady && path == McpResourceBoundary.WorkloadMetadataPath;
            var user = delegatedReady && path == McpResourceBoundary.DelegatedPath;
            var userMetadata = delegatedReady && path == McpResourceBoundary.DelegatedMetadataPath;
            var isPublic = publicEnabled && path == Path;
            if (http.Request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, McpResourceBoundary.WorkloadMetadataPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, McpResourceBoundary.DelegatedMetadataPath, StringComparison.OrdinalIgnoreCase))
            {
                if (!service && !metadata && !user && !userMetadata && !isPublic) { http.Response.StatusCode = 404; return; }
                if (!http.Request.IsHttps ||
                    !string.Equals(http.Request.Host.Host, expected.Host, StringComparison.OrdinalIgnoreCase) ||
                    (http.Request.Host.Port ?? 443) != expected.Port ||
                    !OriginAllowed(http, expected) ||
                    (!service && !user && http.Request.Headers.ContainsKey("Authorization")) ||
                    http.Request.Query.ContainsKey("access_token"))
                {
                    http.Response.StatusCode = 403;
                    return;
                }
                var maxBytes = service && (app.Configuration.GetValue<bool>(StudioArticleTools.Feature) ||
                    app.Configuration.GetValue<bool>(ContentAuthoringTools.Feature)) ? 1024 * 1024 : 32768;
                var size = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (size is { IsReadOnly: false }) size.MaxRequestBodySize = maxBytes;
                if (http.Request.ContentLength > maxBytes)
                {
                    http.Response.StatusCode = 413;
                    return;
                }
                http.Response.Headers.CacheControl = "no-store";
                if (service || user)
                    http.Response.OnStarting(() =>
                    {
                        if (http.Response.StatusCode == 401)
                            http.Response.Headers.Append("WWW-Authenticate",
                                $"Bearer resource_metadata=\"{new Uri(expected, user ? McpResourceBoundary.DelegatedMetadataPath : McpResourceBoundary.WorkloadMetadataPath).AbsoluteUri}\"");
                        return Task.CompletedTask;
                    });
            }
            await next(http);
        });
    }

    // Workload article tools are separately enabled and authorized per request.
    public static void MapWorkload(WebApplication app) =>
        app.MapMcp(McpResourceBoundary.WorkloadPath).RequireAuthorization(McpResourceBoundary.WorkloadPolicy)
            .RequireRateLimiting("workload-mcp");

    public static void MapDelegated(WebApplication app) =>
        app.MapMcp(McpResourceBoundary.DelegatedPath).RequireAuthorization(McpResourceBoundary.DelegatedPolicy)
            .RequireRateLimiting("delegated-mcp");

    public static void MapPublic(WebApplication app) =>
        app.MapMcp(Path).AllowAnonymous().RequireRateLimiting(Policy);

    internal static bool OriginAllowed(HttpContext http, Uri expected)
    {
        if (!http.Request.Headers.TryGetValue("Origin", out var origin) || origin.Count == 0)
            return true;
        var value = origin.ToString().Trim().TrimEnd('/');
        var allowed = expected.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        return string.Equals(value, allowed, StringComparison.OrdinalIgnoreCase);
    }
}
