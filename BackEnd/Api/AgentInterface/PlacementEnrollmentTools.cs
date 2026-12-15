using System.ComponentModel;
using System.Globalization;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Application.Capabilities.PublicContent;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

public sealed record PlacementHandoff(string Url, string Action);
public sealed record EnrollmentPreview(ProgramOfferingCard Offering, string RequestUrl,
    string Action, bool SeatReserved, bool PaymentCreated);

[McpServerToolType]
public sealed class PlacementEnrollmentTools
{
    internal const string Feature = "AgentInterface:PlacementEnrollmentEnabled";

    internal static bool CanDiscover(HttpContext http, string scope, string role = "Student") =>
        http.Request.Path.Value == McpResourceBoundary.DelegatedPath &&
        http.User.Identity?.IsAuthenticated == true &&
        http.User.GetClaim(DelegatedOAuth.RoleClaim) == role && http.User.HasScope(scope);

    internal static Task<int?> StudentAsync(IHttpContextAccessor context, string scope, string feature = Feature) =>
        ResolveActorAsync(context, scope, feature, "Student");

    internal static async Task<int?> ResolveActorAsync(IHttpContextAccessor context, string scope, string feature, string role)
    {
        var http = context.HttpContext;
        if (http == null || http.Request.Path.Value != McpResourceBoundary.DelegatedPath ||
            !http.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>(feature)) return null;
        var auth = await http.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        var principal = auth.Principal;
        if (!auth.Succeeded || principal == null || principal.GetClaim(DelegatedOAuth.RoleClaim) != role ||
            !principal.HasScope(scope) || !await DelegatedOAuth.ResolveAsync(http, principal)) return null;
        var subject = principal.GetClaim(Claims.Subject)!;
        return int.TryParse(subject[DelegatedOAuth.SubjectPrefix.Length..], NumberStyles.None,
            CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }

    private static DiscoveryResult<T> Denied<T>() where T : class => new(false, "forbidden", null);

    private static string SiteUrl(IConfiguration config, string path) =>
        new Uri(McpResourceBoundary.RequireHttpsOrigin(config), path).AbsoluteUri;

    [McpServerTool(Name = "get_placement_request_handoff", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Return the institute's official human placement-request form. No submission, reservation or collection of personal information.")]
    public static DiscoveryResult<PlacementHandoff> GetPlacementRequestHandoff(IConfiguration config) =>
        new(true, null, new(SiteUrl(config, "/placement-request"), "human_request_only"));

    [McpServerTool(Name = "preview_enrollment", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Preview one currently public program class and its current indicative tuition and seats. Does not determine eligibility, reserve a seat, enroll, create an invoice or payment. Complete the request on the official website.")]
    public static async Task<DiscoveryResult<EnrollmentPreview>> PreviewEnrollment(ISender sender, IConfiguration config,
        int programId, int classId, CancellationToken cancellationToken = default)
    {
        if (programId <= 0 || classId <= 0) return new(false, "invalid", null);
        // Reuse the canonical public catalog and fee resolver. Cursor lookup must match the exact ID.
        var result = await sender.Send(new ListPublishedProgramClasses(programId, null, classId - 1, 1), cancellationToken);
        if (!result.Ok) return new(false, result.Error, null);
        var card = result.Data?.Records.SingleOrDefault();
        if (card == null || card.Id != classId) return new(false, "not_found", null);
        return new(true, null, new(card, SiteUrl(config, "/placement-request?classId=" +
            classId.ToString(CultureInfo.InvariantCulture)), "human_request_only", false, false));
    }

    [McpServerTool(Name = "list_placement_options", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List published placement test metadata for the authenticated student. No questions, answers or submission. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<PlacementOption>>> ListPlacementOptions(ISender sender,
        IHttpContextAccessor context, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        if (await StudentAsync(context, AgentScopes.StudentPlacementRead) == null)
            return Denied<DiscoveryPage<PlacementOption>>();
        return await sender.Send(new ListAgentPlacementOptions(afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_placement_attempts", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List only the authenticated student's own placement attempt summaries and recommended levels. No questions or answers. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<OwnPlacementAttempt>>> ListMyPlacementAttempts(ISender sender,
        IHttpContextAccessor context, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await StudentAsync(context, AgentScopes.StudentPlacementRead);
        if (student == null) return Denied<DiscoveryPage<OwnPlacementAttempt>>();
        return await sender.Send(new ListOwnAgentPlacementAttempts(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_enrollments", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("List the authenticated student's own existing enrollment statuses only, including pending payment. No roster, notes or payment execution. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<OwnEnrollment>>> ListMyEnrollments(ISender sender,
        IHttpContextAccessor context, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await StudentAsync(context, AgentScopes.StudentClassesRead);
        if (student == null) return Denied<DiscoveryPage<OwnEnrollment>>();
        return await sender.Send(new ListOwnAgentEnrollments(student.Value, afterId, limit), cancellationToken);
    }

    [McpServerTool(Name = "list_my_waitlist", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Read the authenticated student's own stored waitlist statuses and offer expiry, without updating queues or sending notifications. An expired offer is not actionable. Cursor afterId, limit 1-20.")]
    public static async Task<DiscoveryResult<DiscoveryPage<OwnWaitlistEntry>>> ListMyWaitlist(ISender sender,
        IHttpContextAccessor context, int afterId = 0, int limit = 10, CancellationToken cancellationToken = default)
    {
        var student = await StudentAsync(context, AgentScopes.StudentClassesRead);
        if (student == null) return Denied<DiscoveryPage<OwnWaitlistEntry>>();
        return await sender.Send(new ListOwnAgentWaitlist(student.Value, afterId, limit), cancellationToken);
    }
}
