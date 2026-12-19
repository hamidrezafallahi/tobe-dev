using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

public static class McpOAuthHosting
{
    public const string TokenPath = McpResourceBoundary.IssuerPath + "token";
    public const string DiscoveryPath = McpResourceBoundary.IssuerPath + ".well-known/openid-configuration";
    public const string AuthorizationServerMetadataPath = "/.well-known/oauth-authorization-server/api/mcp-identity/";
    public const string JwksPath = McpResourceBoundary.IssuerPath + "jwks";

    public static Uri Issuer(IConfiguration config) =>
        new(McpResourceBoundary.RequireHttpsOrigin(config), McpResourceBoundary.IssuerPath);

    public static bool AddWorkload(IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        var enabled = config.GetValue<bool>("McpIdentity:Enabled");
        var workload = config.GetValue<bool>("AgentInterface:ServiceEnabled");
        var delegated = config.GetValue<bool>("AgentInterface:UserEnabled");
        if (!enabled && !workload && !delegated) return false;
        if (!enabled || !workload)
            throw new InvalidOperationException("Staged MCP identity requires explicit workload activation.");
        if (delegated) _ = DelegatedOAuth.ConsentOrigin(config);
        if (!env.IsDevelopment() && !env.IsStaging())
        {
            if (!env.IsProduction()
                || !config.GetValue<bool>("AgentInterface:ProductionEnabled")
                || !config.GetValue<bool>("McpIdentity:ProductionEnabled"))
                throw new InvalidOperationException("Workload OAuth requires Development/Staging or explicit Production opt-in.");
        }
        var connection = McpIdentityDbContext.RequireSeparateDatabase(
            config.GetConnectionString("McpIdentity"), config.GetConnectionString("DefaultConnection"));
        var issuer = Issuer(config);
        if (!string.Equals(config["McpIdentity:Issuer"], issuer.AbsoluteUri, StringComparison.Ordinal))
            throw new InvalidOperationException("Configure the exact HTTPS MCP identity issuer.");
        var resource = McpResourceBoundary.Resource(config, McpResourceKind.Workload);

        X509Certificate2? signing = null, encryption = null;
        if (!env.IsDevelopment())
        {
            signing = LoadCertificate(config, "Signing");
            encryption = LoadCertificate(config, "Encryption");
            if (signing.Thumbprint == encryption.Thumbprint)
                throw new InvalidOperationException("Use separate signing and encryption certificates.");
        }
        services.AddDbContext<McpIdentityDbContext>(o => McpIdentityDbContext.Configure(o, connection));
        services.AddOpenIddict()
            .AddCore(o =>
            {
                o.UseEntityFrameworkCore().UseDbContext<McpIdentityDbContext>();
                o.DisableEntityCaching();
            })
            .AddServer(o =>
            {
                o.SetIssuer(issuer);
                o.SetTokenEndpointUris(new Uri(issuer, "token"));
                o.SetConfigurationEndpointUris(new Uri(issuer, ".well-known/openid-configuration"),
                    new Uri(issuer.GetLeftPart(UriPartial.Authority) + AuthorizationServerMetadataPath));
                o.SetJsonWebKeySetEndpointUris(new Uri(issuer, "jwks"));
                o.AllowClientCredentialsFlow();
                if (delegated)
                {
                    o.SetAuthorizationEndpointUris(new Uri(issuer, "authorize"));
                    o.AllowAuthorizationCodeFlow();
                    o.RequireProofKeyForCodeExchange();
                    o.SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(2));
                    o.RegisterResources(DelegatedOAuth.Resource(config));
                    o.RegisterScopes(DelegatedOAuth.Scopes);
                    o.UseAspNetCore().EnableAuthorizationEndpointPassthrough();
                }
                o.RegisterResources(resource);
                o.RegisterScopes(AgentScopes.WorkloadScopes);
                o.SetAccessTokenLifetime(TimeSpan.FromMinutes(5));
                if (env.IsDevelopment()) o.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                else o.AddSigningCertificate(signing!).AddEncryptionCertificate(encryption!);
                o.UseAspNetCore().EnableTokenEndpointPassthrough();
            })
            .AddValidation(o =>
            {
                o.UseLocalServer();
                o.AddAudiences(resource);
                if (delegated) o.AddAudiences(DelegatedOAuth.Resource(config));
                o.EnableTokenEntryValidation();
                o.UseAspNetCore();
            });

        // No changes to the existing default website Bearer scheme.
        services.AddScoped<IAuthorizationHandler, WorkloadAuthorizationHandler>();
        services.AddAuthorization(o => o.AddPolicy(McpResourceBoundary.WorkloadPolicy, p =>
        {
            p.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
            p.RequireAuthenticatedUser();
            p.AddRequirements(new WorkloadRequirement());
        }));
        if (delegated) DelegatedOAuth.AddAuthorization(services);
        return true;
    }

    private static X509Certificate2 LoadCertificate(IConfiguration config, string name)
    {
        var path = config[$"McpIdentity:{name}CertificatePath"];
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException($"{name} certificate required.");
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, config[$"McpIdentity:{name}CertificatePassword"],
            X509KeyStorageFlags.EphemeralKeySet);
        using var key = certificate.GetRSAPrivateKey();
        var now = DateTime.UtcNow;
        if (key is null || key.KeySize < 2048 || certificate.NotBefore.ToUniversalTime() > now ||
            certificate.NotAfter.ToUniversalTime() <= now)
        {
            certificate.Dispose();
            throw new InvalidOperationException($"{name} requires a current RSA private key of at least 2048 bits.");
        }
        return certificate;
    }

    // Before OpenIddict authentication: bound token requests, no browser/forwarded-origin bypass.
    public static void UseIssuerGuard(WebApplication app)
    {
        var expected = McpResourceBoundary.RequireHttpsOrigin(app.Configuration);
        var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
        });
        app.Lifetime.ApplicationStopped.Register(limiter.Dispose);
        app.Use(async (http, next) =>
        {
            var path = http.Request.Path.Value;
            if (http.Request.Path.StartsWithSegments("/api/mcp-identity", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, AuthorizationServerMetadataPath, StringComparison.OrdinalIgnoreCase))
            {
                var consent = DelegatedOAuth.Enabled(app.Configuration) && path is (DelegatedOAuth.AuthorizePath or DelegatedOAuth.SessionPath or DelegatedOAuth.GrantsPath);
                if (!consent && path is not (TokenPath or DiscoveryPath or AuthorizationServerMetadataPath or JwksPath))
                { http.Response.StatusCode = 404; return; }
                if (!http.Request.IsHttps || !string.Equals(http.Request.Host.Host, expected.Host, StringComparison.OrdinalIgnoreCase) ||
                    (http.Request.Host.Port ?? 443) != expected.Port || http.Request.Headers.ContainsKey("Origin"))
                { http.Response.StatusCode = 403; return; }
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Headers["Referrer-Policy"] = "no-referrer";
                if (consent)
                {
                    var size = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
                    if (size is { IsReadOnly: false }) size.MaxRequestBodySize = 8192;
                    if (http.Request.ContentLength > 8192 || http.Request.QueryString.Value?.Length > 4096)
                    { http.Response.StatusCode = 413; return; }
                    if ((path == DelegatedOAuth.SessionPath && !HttpMethods.IsGet(http.Request.Method)) ||
                        (HttpMethods.IsPost(http.Request.Method) && http.Request.QueryString.HasValue))
                    { http.Response.StatusCode = 400; return; }
                    using var lease = limiter.AttemptAcquire(1);
                    if (!lease.IsAcquired) { http.Response.StatusCode = 429; return; }
                }
                if (path == TokenPath)
                {
                    if (http.Request.QueryString.HasValue || !HttpMethods.IsPost(http.Request.Method))
                    { http.Response.StatusCode = 400; return; }
                    const int cap = 8192;
                    var size = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
                    if (size is { IsReadOnly: false }) size.MaxRequestBodySize = cap;
                    if (http.Request.ContentLength > cap) { http.Response.StatusCode = 413; return; }
                    using var lease = limiter.AttemptAcquire(1);
                    if (!lease.IsAcquired) { http.Response.StatusCode = 429; return; }
                }
            }
            await next(http);
        });
    }

    public static void MapEndpoints(WebApplication app)
    {
        app.MapPost(TokenPath, IssueToken).AllowAnonymous();
        if (DelegatedOAuth.Enabled(app.Configuration)) DelegatedOAuth.MapEndpoints(app);
        app.MapGet(McpResourceBoundary.WorkloadMetadataPath, () => Results.Json(new
        {
            resource = McpResourceBoundary.Resource(app.Configuration, McpResourceKind.Workload),
            authorization_servers = new[] { Issuer(app.Configuration).AbsoluteUri },
            scopes_supported = AgentScopes.WorkloadScopes,
            bearer_methods_supported = new[] { "header" }
        })).AllowAnonymous();
    }

    private static IResult Denied(string error) => Results.Forbid(new AuthenticationProperties(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = error
    }), new[] { OpenIddictServerAspNetCoreDefaults.AuthenticationScheme });

    private static async Task<IResult> IssueToken(HttpContext http, IOpenIddictApplicationManager applications, IConfiguration config)
    {
        var request = http.GetOpenIddictServerRequest();
        if (request is null) return Results.NotFound();
        if (request.IsAuthorizationCodeGrantType()) return await DelegatedOAuth.ExchangeCode(http, request, config);
        var scopes = request.GetScopes();
        var resource = McpResourceBoundary.Resource(config, McpResourceKind.Workload);
        if (!request.IsClientCredentialsGrantType() || !WorkloadClients.IsValidId(request.ClientId) ||
            !scopes.Contains(AgentScopes.ArticlesRead) || scopes.Any(s => !AgentScopes.IsWorkloadScope(s)))
            return Denied(Errors.InvalidScope);
        if (!request.GetResources().SequenceEqual(new[] { resource }, StringComparer.Ordinal))
            return Denied("invalid_target");
        if (!await WorkloadClients.HasCurrentGrantAsync(applications, config, request.ClientId!, scopes, http.RequestAborted))
            return Denied(Errors.UnauthorizedClient);

        // Confidential client authentication and permission checks were already performed by OpenIddict.
        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType);
        identity.SetClaim(Claims.Subject, request.ClientId);
        identity.SetScopes(scopes);
        identity.SetResources(resource);
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    public static async Task RequireMigratedAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<McpIdentityDbContext>();
        if (db.Database.HasPendingModelChanges() || (await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("MCP identity schema requires explicit reviewed migration.");
    }
}

public sealed record WorkloadRequirement : IAuthorizationRequirement;

public sealed class WorkloadAuthorizationHandler(IOpenIddictApplicationManager applications, IConfiguration config)
    : AuthorizationHandler<WorkloadRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, WorkloadRequirement requirement)
    {
        var user = context.User;
        var id = user.GetClaim(Claims.Subject);
        var scopes = user.GetScopes();
        if (user.Identity?.IsAuthenticated != true || !WorkloadClients.IsValidId(id) ||
            !user.HasScope(AgentScopes.ArticlesRead) ||
            !McpResourceBoundary.HasExactProtectedAudience(config, McpResourceKind.Workload, user.GetAudiences()) ||
            !await WorkloadClients.HasCurrentGrantAsync(applications, config, id!, scopes,
                (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None))
            return;
        context.Succeed(requirement);
    }
}
