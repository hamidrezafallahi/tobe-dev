using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using MediatR;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

public static class DelegatedOAuth
{
    public const string AuthorizePath = McpResourceBoundary.IssuerPath + "authorize";
    public const string SessionPath = McpResourceBoundary.IssuerPath + "consent-session";
    public const string GrantsPath = McpResourceBoundary.IssuerPath + "consent-grants";
    public const string HumanPolicy = "TobeMcpConsentHuman";
    public const string ClientClaim = "tobe_agent_client";
    public const string SessionClaim = "tobe_agent_session";
    public const string RoleClaim = "tobe_agent_primary_role";
    public const string SubjectPrefix = "tobe-user:";
    public static readonly string[] Scopes = [AgentScopes.ProfileRead, AgentScopes.StudentClassesRead,
        AgentScopes.StudentPlacementRead, AgentScopes.StudentAssignmentsRead, AgentScopes.StudentProgressRead,
        AgentScopes.StudentInvoicesRead, AgentScopes.StudentNotificationsRead, AgentScopes.TeacherClassesRead, AgentScopes.TeacherAttendanceRead,
        AgentScopes.TeacherAssignmentsRead, AgentScopes.TeacherGradebookRead];

    public static bool Enabled(IConfiguration config) => config.GetValue<bool>("McpIdentity:Enabled") &&
        config.GetValue<bool>("AgentInterface:UserEnabled");

    public static string Resource(IConfiguration config) => McpResourceBoundary.Resource(config, McpResourceKind.DelegatedUser);
    public static bool ValidId(string? id) => id is not null &&
        Regex.IsMatch(id, "^delegated-[a-z0-9][a-z0-9._-]{0,53}$", RegexOptions.CultureInvariant);

    public static Uri ConsentOrigin(IConfiguration config)
    {
        if (!Uri.TryCreate(config["McpIdentity:ConsentOrigin"], UriKind.Absolute, out var origin) ||
            origin.Scheme != "https" || origin.AbsolutePath != "/" || origin.UserInfo.Length != 0 ||
            origin.Query.Length != 0 || origin.Fragment.Length != 0 ||
            string.IsNullOrWhiteSpace(config["McpIdentity:ConsentBridgeSecret"]) ||
            Encoding.UTF8.GetByteCount(config["McpIdentity:ConsentBridgeSecret"]!) < 32)
            throw new InvalidOperationException("Explicit HTTPS consent origin and a strong server-only bridge secret are required.");
        return origin;
    }

    private static bool ValidCallback(string? value) => value is { Length: > 0 and <= 500 } &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsoluteUri == value;

    public static OpenIddictApplicationDescriptor Descriptor(string id, string redirectUri, IEnumerable<string> scopes, string resource)
    {
        var requested = scopes.Distinct(StringComparer.Ordinal).ToArray();
        if (!ValidId(id) || !ValidCallback(redirectUri) || requested.Length == 0 || requested.Any(s => !AgentScopes.IsDelegatedScope(s)) ||
            !Uri.TryCreate(resource, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.AbsolutePath != McpResourceBoundary.DelegatedPath || uri.UserInfo.Length != 0 || uri.Query.Length != 0 ||
            uri.Fragment.Length != 0 || uri.AbsoluteUri != resource)
            throw new InvalidOperationException("Invalid delegated OAuth client, scopes or exact resource/callback.");
        var descriptor = new OpenIddictApplicationDescriptor { ClientId = id, DisplayName = id, ClientType = ClientTypes.Public };
        descriptor.RedirectUris.Add(new Uri(redirectUri));
        descriptor.Permissions.UnionWith([Permissions.Endpoints.Authorization, Permissions.Endpoints.Token,
            Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code, Permissions.Prefixes.Resource + resource]);
        descriptor.Requirements.Add(Requirements.Features.ProofKeyForCodeExchange);
        foreach (var scope in requested) descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        return descriptor;
    }

    public static async Task<bool> TryRunOperatorAsync(WebApplication app)
    {
        var operation = app.Configuration["mcp-delegated-client"];
        if (string.IsNullOrEmpty(operation)) return false;
        if (!Enabled(app.Configuration) || operation is not ("create" or "revoke"))
            throw new InvalidOperationException("Enable staged delegated OAuth and choose create/revoke.");
        await McpOAuthHosting.RequireMigratedAsync(app);
        await using var scope = app.Services.CreateAsyncScope();
        var apps = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var grants = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var tokens = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        var id = app.Configuration["McpIdentity:DelegatedProvision:ClientId"] ?? "";
        if (!ValidId(id)) throw new InvalidOperationException("Use a dedicated delegated- client ID.");
        var existing = await apps.FindByClientIdAsync(id);
        if (operation == "create")
        {
            if (existing != null || !app.Configuration.GetValue<bool>($"McpIdentity:DelegatedClients:{id}"))
                throw new InvalidOperationException("New client ID and operator marker required.");
            await apps.CreateAsync(Descriptor(id, app.Configuration["McpIdentity:DelegatedProvision:RedirectUri"] ?? "",
                app.Configuration.GetSection("McpIdentity:DelegatedProvision:Scopes").Get<string[]>() ?? [], Resource(app.Configuration)));
        }
        else
        {
            if (existing == null || !await apps.HasClientTypeAsync(existing, ClientTypes.Public))
                throw new InvalidOperationException("Dedicated delegated client not found.");
            var descriptor = new OpenIddictApplicationDescriptor();
            await apps.PopulateAsync(descriptor, existing);
            descriptor.Permissions.Clear();
            await apps.UpdateAsync(existing, descriptor);
            var appId = (await apps.GetIdAsync(existing))!;
            await grants.RevokeByApplicationIdAsync(appId);
            await tokens.RevokeByApplicationIdAsync(appId);
        }
        return true;
    }

    private static async Task<object?> CurrentClient(HttpContext http, string? id, IEnumerable<string> scopes)
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        var requested = scopes.ToArray();
        if (!Enabled(config) || !ValidId(id) || !config.GetValue<bool>($"McpIdentity:DelegatedClients:{id}") ||
            requested.Length == 0 || requested.Any(s => !AgentScopes.IsDelegatedScope(s))) return null;
        var apps = http.RequestServices.GetRequiredService<IOpenIddictApplicationManager>();
        var ct = http.RequestAborted;
        var client = await apps.FindByClientIdAsync(id!, ct);
        if (client == null || !await apps.HasClientTypeAsync(client, ClientTypes.Public, ct) ||
            await apps.HasPermissionAsync(client, Permissions.GrantTypes.ClientCredentials, ct)) return null;
        foreach (var permission in new[] { Permissions.Endpoints.Authorization, Permissions.Endpoints.Token,
            Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code, Permissions.Prefixes.Resource + Resource(config) }
            .Concat(requested.Select(s => Permissions.Prefixes.Scope + s)))
            if (!await apps.HasPermissionAsync(client, permission, ct)) return null;
        return client;
    }

    public static bool ValidRequest(OpenIddictRequest request, IConfiguration config) =>
        request.ResponseType == "code" && (request.ResponseMode == null || request.ResponseMode == "query") &&
        request.CodeChallengeMethod == "S256" && request.CodeChallenge is { Length: 43 } challenge &&
        Regex.IsMatch(challenge, "^[A-Za-z0-9_-]{43}$", RegexOptions.CultureInvariant) &&
        request.State is { Length: >= 16 and <= 512 } && ValidCallback(request.RedirectUri) &&
        request.GetResources().SequenceEqual(new[] { Resource(config) }, StringComparer.Ordinal) &&
        request.GetScopes().Length > 0 && request.GetScopes().All(AgentScopes.IsDelegatedScope) &&
        string.IsNullOrEmpty(request.RequestUri) && string.IsNullOrEmpty((string?)request.GetParameter("request")) &&
        (string.IsNullOrEmpty(request.Prompt) || request.Prompt == "consent");

    private static IResult Error(string error) => Results.Forbid(new AuthenticationProperties(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = error
    }), [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);

    private static bool BridgeAuthenticated(HttpContext http, IConfiguration config)
    {
        if (!http.Request.Headers.TryGetValue("X-Tobe-Consent-Bridge", out var supplied) || supplied.Count != 1 ||
            string.IsNullOrEmpty(config["McpIdentity:ConsentBridgeSecret"])) return false;
        return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(supplied[0]!)),
            SHA256.HashData(Encoding.UTF8.GetBytes(config["McpIdentity:ConsentBridgeSecret"]!)));
    }

    private static async Task<(AgentUserIdentity User, int SessionId)?> CurrentHuman(HttpContext http, ISender sender)
    {
        var actor = http.User.GetUserId();
        if (actor is null || !int.TryParse(http.User.FindFirstValue("tobe_session_id"), out var session) || session <= 0)
            return null;
        var current = await sender.Send(new ResolveAgentSession(actor.Value, session), http.RequestAborted);
        return current is not null && current.PrimaryRole == http.User.GetRole() ? (current, session) : null;
    }

    public static void AddAuthorization(IServiceCollection services)
    {
        services.AddScoped<IAuthorizationHandler, DelegatedAuthorizationHandler>();
        services.AddAuthorization(o =>
        {
            o.AddPolicy(HumanPolicy, p => p.AddAuthenticationSchemes("Bearer").RequireAuthenticatedUser());
            o.AddPolicy(McpResourceBoundary.DelegatedPolicy, p => p
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new DelegatedRequirement()));
        });
    }

    public static void MapEndpoints(WebApplication app)
    {
        app.MapGet(AuthorizePath, (Func<HttpContext, Task<IResult>>)BeginConsent).AllowAnonymous();
        app.MapPost(AuthorizePath, ApproveConsent).RequireAuthorization(HumanPolicy);
        app.MapGet(SessionPath, ConsentSession).RequireAuthorization(HumanPolicy);
        app.MapGet(GrantsPath, ListOwnGrants).RequireAuthorization(HumanPolicy);
        app.MapPost(GrantsPath, RevokeOwnGrant).RequireAuthorization(HumanPolicy);
        app.MapGet(McpResourceBoundary.DelegatedMetadataPath, () => Results.Json(new
        {
            resource = Resource(app.Configuration),
            authorization_servers = new[] { McpOAuthHosting.Issuer(app.Configuration).AbsoluteUri },
            scopes_supported = Scopes, bearer_methods_supported = new[] { "header" }
        })).AllowAnonymous();
    }

    private static async Task<IResult> BeginConsent(HttpContext http)
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        var request = http.GetOpenIddictServerRequest();
        if (request == null || !ValidRequest(request, config) ||
            await CurrentClient(http, request.ClientId, request.GetScopes()) == null)
            return Results.BadRequest(new { error = "invalid_request" });
        var query = QueryString.Create(new Dictionary<string, string?>
        {
            ["client_id"] = request.ClientId, ["redirect_uri"] = request.RedirectUri, ["response_type"] = "code",
            ["scope"] = string.Join(" ", request.GetScopes()), ["state"] = request.State,
            ["code_challenge"] = request.CodeChallenge, ["code_challenge_method"] = "S256",
            ["resource"] = Resource(config), ["response_mode"] = "query"
        });
        return Results.Redirect(new Uri(ConsentOrigin(config), "/auth/agent-consent").AbsoluteUri + query);
    }

    private static async Task<IResult> ConsentSession(HttpContext http, ISender sender, IConfiguration config)
    {
        if (!BridgeAuthenticated(http, config)) return Results.Forbid();
        var actor = await CurrentHuman(http, sender);
        if (actor == null) return Results.Unauthorized();
        return Results.Ok(new { userId = actor.Value.User.UserId, primaryRole = actor.Value.User.PrimaryRole,
            scopes = Scopes.Where(s => AgentScopes.IsRoleEligible(actor.Value.User.PrimaryRole, s)).ToArray() });
    }

    private sealed record GrantSummary(string Id, string ClientId, string[] Scopes);

    private static async Task<GrantSummary?> DescribeOwnGrant(object grant, string subject,
        IOpenIddictAuthorizationManager grants, IOpenIddictApplicationManager apps, CancellationToken ct)
    {
        if (await grants.GetSubjectAsync(grant, ct) != subject ||
            !await grants.HasStatusAsync(grant, Statuses.Valid, ct)) return null;
        var properties = await grants.GetPropertiesAsync(grant, ct);
        if (!properties.ContainsKey(SessionClaim) || !properties.ContainsKey(RoleClaim)) return null;
        var scopes = (await grants.GetScopesAsync(grant, ct)).ToArray();
        if (scopes.Length == 0 || scopes.Any(s => !AgentScopes.IsDelegatedScope(s))) return null;
        var appId = await grants.GetApplicationIdAsync(grant, ct);
        var client = appId == null ? null : await apps.FindByIdAsync(appId, ct);
        if (client == null || !await apps.HasClientTypeAsync(client, ClientTypes.Public, ct)) return null;
        var clientId = await apps.GetClientIdAsync(client, ct);
        var id = await grants.GetIdAsync(grant, ct);
        return ValidId(clientId) && id != null ? new GrantSummary(id, clientId!, scopes) : null;
    }

    private static async Task<IResult> ListOwnGrants(HttpContext http, ISender sender, IConfiguration config,
        IOpenIddictAuthorizationManager grants, IOpenIddictApplicationManager apps)
    {
        if (!BridgeAuthenticated(http, config)) return Results.Forbid();
        var actor = await CurrentHuman(http, sender);
        if (actor == null) return Results.Unauthorized();
        var subject = SubjectPrefix + actor.Value.User.UserId.ToString(CultureInfo.InvariantCulture);
        var ct = http.RequestAborted;
        var candidates = new List<object>();
        // Finish the store enumeration before other queries on the scoped identity database.
        await foreach (var grant in grants.FindBySubjectAsync(subject, ct))
        {
            candidates.Add(grant);
            if (candidates.Count == 101) break;
        }
        var entries = new List<GrantSummary>();
        foreach (var grant in candidates.Take(100))
        {
            var entry = await DescribeOwnGrant(grant, subject, grants, apps, ct);
            if (entry != null) entries.Add(entry);
        }
        return Results.Ok(new { grants = entries, truncated = candidates.Count > 100 });
    }

    private static async Task<IResult> RevokeOwnGrant(HttpContext http, ISender sender, IConfiguration config,
        IOpenIddictAuthorizationManager grants, IOpenIddictApplicationManager apps, IOpenIddictTokenManager tokens)
    {
        if (!BridgeAuthenticated(http, config)) return Results.Forbid();
        var actor = await CurrentHuman(http, sender);
        if (actor == null) return Results.Unauthorized();
        if (!http.Request.HasFormContentType) return Results.BadRequest();
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        if (form.Count != 1 || form["grant_id"].Count != 1 ||
            !Guid.TryParseExact(form["grant_id"][0], "D", out var id)) return Results.BadRequest();
        var ct = http.RequestAborted;
        var subject = SubjectPrefix + actor.Value.User.UserId.ToString(CultureInfo.InvariantCulture);
        var grant = await grants.FindByIdAsync(id.ToString("D"), ct);
        // Same result for missing, foreign, non-delegated and already revoked grants.
        if (grant == null || await DescribeOwnGrant(grant, subject, grants, apps, ct) == null)
            return Results.NotFound();
        if (!await grants.TryRevokeAsync(grant, ct)) return Results.Conflict();
        // Grant validation already denies subsequent code exchanges and protected requests.
        await tokens.RevokeByAuthorizationIdAsync(id.ToString("D"), ct);
        return Results.NoContent();
    }

    // The dedicated bridge authenticates the frontend that verified the cookie-bound HMAC.
    // The durable unique insert consumes both approve and deny tickets before issuing a code.
    private static async Task<bool> ConsumeConsentTicket(HttpContext http, IFormCollection form)
    {
        if (form["consent_ticket"].Count != 1 || form["consent_expires"].Count != 1 ||
            form["consent_ticket"][0] is not string ticket ||
            !Regex.IsMatch(ticket, "^[a-f0-9]{64}$", RegexOptions.CultureInvariant) ||
            !long.TryParse(form["consent_expires"][0], NumberStyles.None, CultureInfo.InvariantCulture, out var expires))
            return false;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (expires <= now || expires > now + 300000) return false;
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(ticket)));
        var db = http.RequestServices.GetRequiredService<McpIdentityDbContext>();
        var ct = http.RequestAborted;
        // Only remove decisions whose signed tickets can no longer be accepted.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "McpConsentDecisions" WHERE "Fingerprint" IN (
                SELECT "Fingerprint" FROM "McpConsentDecisions"
                WHERE "ExpiresAtUnixMs" < {now - 600000} LIMIT 1000
            )
            """, ct);
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "McpConsentDecisions" ("Fingerprint", "ExpiresAtUnixMs")
            VALUES ({fingerprint}, {expires}) ON CONFLICT ("Fingerprint") DO NOTHING
            """, ct) == 1;
    }

    private static async Task<IResult> ApproveConsent(HttpContext http, ISender sender, IConfiguration config,
        IOpenIddictApplicationManager apps, IOpenIddictAuthorizationManager grants)
    {
        var request = http.GetOpenIddictServerRequest();
        if (request == null || !ValidRequest(request, config) || !BridgeAuthenticated(http, config) ||
            !http.Request.HasFormContentType) return Error(Errors.InvalidRequest);
        var client = await CurrentClient(http, request.ClientId, request.GetScopes());
        var actor = await CurrentHuman(http, sender);
        if (client == null || actor == null || request.GetScopes().Any(s => !AgentScopes.IsRoleEligible(actor.Value.User.PrimaryRole, s)))
            return Error(Errors.AccessDenied);
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        if (form["decision"].Count != 1 || form["decision"][0] is not ("approve" or "deny"))
            return Error(Errors.InvalidRequest);
        if (!await ConsumeConsentTicket(http, form)) return Error(Errors.AccessDenied);
        if (form["decision"][0] != "approve") return Error(Errors.AccessDenied);
        var subject = SubjectPrefix + actor.Value.User.UserId.ToString(CultureInfo.InvariantCulture);
        var session = actor.Value.SessionId.ToString(CultureInfo.InvariantCulture);
        var role = actor.Value.User.PrimaryRole;
        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType);
        identity.SetClaim(Claims.Subject, subject);
        identity.AddClaim(new Claim(ClientClaim, request.ClientId!).SetDestinations(Destinations.AccessToken));
        identity.AddClaim(new Claim(SessionClaim, session).SetDestinations(Destinations.AccessToken));
        identity.AddClaim(new Claim(RoleClaim, role).SetDestinations(Destinations.AccessToken));
        identity.SetScopes(request.GetScopes());
        identity.SetResources(Resource(config));
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await apps.GetIdAsync(client, http.RequestAborted),
            Subject = subject, Status = Statuses.Valid, Type = AuthorizationTypes.Permanent
        };
        descriptor.Scopes.UnionWith(request.GetScopes());
        descriptor.Properties[SessionClaim] = JsonSerializer.SerializeToElement(session);
        descriptor.Properties[RoleClaim] = JsonSerializer.SerializeToElement(role);
        var grant = await grants.CreateAsync(descriptor, http.RequestAborted);
        identity.SetAuthorizationId(await grants.GetIdAsync(grant, http.RequestAborted));
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    public static async Task<IResult> ExchangeCode(HttpContext http, OpenIddictRequest request, IConfiguration config)
    {
        if (!Enabled(config) || !request.GetResources().SequenceEqual(new[] { Resource(config) }, StringComparer.Ordinal))
            return Error("invalid_target");
        var auth = await http.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var principal = auth.Principal;
        if (principal == null || principal.GetClaim(ClientClaim) != request.ClientId ||
            !principal.GetResources().SequenceEqual(new[] { Resource(config) }, StringComparer.Ordinal) ||
            (!request.GetScopes().IsEmpty && !request.GetScopes().ToHashSet(StringComparer.Ordinal).SetEquals(principal.GetScopes())) ||
            !await ResolveAsync(http, principal, false))
            return Error(Errors.InvalidGrant);
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    // Only called after OpenIddict cryptographic validation; no claim alone establishes authority.
    public static async Task<bool> ResolveAsync(HttpContext http, ClaimsPrincipal principal, bool checkAudience = true)
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        if (!Enabled(config) || principal.Identity?.IsAuthenticated != true ||
            (checkAudience && !McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.DelegatedUser, principal.GetAudiences())))
            return false;
        var subject = principal.GetClaim(Claims.Subject);
        var session = principal.GetClaim(SessionClaim);
        var role = principal.GetClaim(RoleClaim);
        if (subject == null || !subject.StartsWith(SubjectPrefix, StringComparison.Ordinal) ||
            !int.TryParse(subject[SubjectPrefix.Length..], out var userId) || userId <= 0 ||
            subject != SubjectPrefix + userId.ToString(CultureInfo.InvariantCulture) ||
            !int.TryParse(session, out var sessionId) || sessionId <= 0 || role == null) return false;
        var scopes = principal.GetScopes();
        var client = await CurrentClient(http, principal.GetClaim(ClientClaim), scopes);
        var grantId = principal.GetAuthorizationId();
        if (client == null || string.IsNullOrWhiteSpace(grantId)) return false;
        var apps = http.RequestServices.GetRequiredService<IOpenIddictApplicationManager>();
        var grants = http.RequestServices.GetRequiredService<IOpenIddictAuthorizationManager>();
        var ct = http.RequestAborted;
        var grant = await grants.FindByIdAsync(grantId, ct);
        if (grant == null || !await grants.HasStatusAsync(grant, Statuses.Valid, ct) ||
            await grants.GetSubjectAsync(grant, ct) != subject ||
            await grants.GetApplicationIdAsync(grant, ct) != await apps.GetIdAsync(client, ct) ||
            !(await grants.GetScopesAsync(grant, ct)).ToHashSet(StringComparer.Ordinal).SetEquals(scopes)) return false;
        var properties = await grants.GetPropertiesAsync(grant, ct);
        if (!properties.TryGetValue(SessionClaim, out var boundSession) || boundSession.ValueKind != JsonValueKind.String ||
            boundSession.GetString() != session || !properties.TryGetValue(RoleClaim, out var boundRole) ||
            boundRole.ValueKind != JsonValueKind.String || boundRole.GetString() != role) return false;
        var actor = await http.RequestServices.GetRequiredService<ISender>().Send(new ResolveAgentSession(userId, sessionId), ct);
        return actor != null && actor.PrimaryRole == role && scopes.All(s => AgentScopes.IsRoleEligible(role, s));
    }
}

public sealed record DelegatedRequirement : IAuthorizationRequirement;
public sealed class DelegatedAuthorizationHandler : AuthorizationHandler<DelegatedRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, DelegatedRequirement requirement)
    {
        if (context.Resource is HttpContext http && await DelegatedOAuth.ResolveAsync(http, context.User))
            context.Succeed(requirement);
    }
}
