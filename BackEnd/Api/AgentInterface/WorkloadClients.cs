using System.Text.RegularExpressions;
using LanguageInstitute.Application.Capabilities.AgentIdentity;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Api.AgentInterface;

public static class WorkloadClients
{
    public static bool IsValidId(string? id) => id is not null &&
        Regex.IsMatch(id, "^workload-[a-z0-9][a-z0-9._-]{0,54}$", RegexOptions.CultureInvariant);

    public static async Task<bool> HasCurrentGrantAsync(IOpenIddictApplicationManager apps, IConfiguration config,
        string id, IEnumerable<string> scopes, CancellationToken ct)
    {
        if (!IsValidId(id) || !config.GetValue<bool>("McpIdentity:Enabled") ||
            !config.GetValue<bool>("AgentInterface:ServiceEnabled") ||
            !config.GetValue<bool>($"McpIdentity:WorkloadClients:{id}")) return false;
        var requested = scopes.ToArray();
        if (!requested.Contains(AgentScopes.ArticlesRead, StringComparer.Ordinal) ||
            requested.Any(s => !AgentScopes.IsWorkloadScope(s))) return false;
        var app = await apps.FindByClientIdAsync(id, ct);
        if (app is null || !await apps.HasClientTypeAsync(app, ClientTypes.Confidential, ct)) return false;
        var resource = McpResourceBoundary.Resource(config, McpResourceKind.Workload);
        foreach (var permission in new[] { Permissions.Endpoints.Token, Permissions.GrantTypes.ClientCredentials,
            Permissions.Prefixes.Resource + resource }.Concat(requested.Select(s => Permissions.Prefixes.Scope + s)))
            if (!await apps.HasPermissionAsync(app, permission, ct)) return false;
        return true;
    }

    public static OpenIddictApplicationDescriptor Descriptor(string id, string secret, IEnumerable<string> scopes, string resource)
    {
        if (!IsValidId(id)) throw new InvalidOperationException("Use a dedicated workload- client ID.");
        ValidateSecret(secret);
        var permitted = scopes.Distinct(StringComparer.Ordinal).ToArray();
        if (!permitted.Contains(AgentScopes.ArticlesRead, StringComparer.Ordinal) || permitted.Any(s => !AgentScopes.IsWorkloadScope(s)))
            throw new InvalidOperationException("Explicit workload scopes including articles.read are required.");
        if (!Uri.TryCreate(resource, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.AbsolutePath != McpResourceBoundary.WorkloadPath || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsoluteUri != resource)
            throw new InvalidOperationException("Invalid workload resource.");
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = id, ClientSecret = secret, ClientType = ClientTypes.Confidential, DisplayName = id
        };
        descriptor.Permissions.Add(Permissions.Endpoints.Token);
        descriptor.Permissions.Add(Permissions.GrantTypes.ClientCredentials);
        descriptor.Permissions.Add(Permissions.Prefixes.Resource + resource);
        foreach (var scope in permitted) descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        return descriptor;
    }

    // Explicit operator-only command, no HTTP provisioning, no auto-seed credentials.
    public static async Task<bool> TryRunOperatorAsync(WebApplication app, bool enabled)
    {
        var operation = app.Configuration["mcp-identity-operation"];
        if (string.IsNullOrEmpty(operation)) return false;
        if (!enabled || operation is not ("migrate" or "create" or "rotate" or "revoke"))
            throw new InvalidOperationException("Enable staged MCP identity and specify migrate/create/rotate/revoke.");
        if (operation == "migrate")
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<McpIdentityDbContext>();
            if (db.Database.HasPendingModelChanges()) throw new InvalidOperationException("MCP identity model drift.");
            await db.Database.MigrateAsync();
            return true;
        }

        await McpOAuthHosting.RequireMigratedAsync(app);
        await using var services = app.Services.CreateAsyncScope();
        var manager = services.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var tokens = services.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        var id = app.Configuration["McpIdentity:Provision:ClientId"] ?? "";
        if (!IsValidId(id)) throw new InvalidOperationException("Use a dedicated workload- client ID.");
        var existing = await manager.FindByClientIdAsync(id);
        if (operation == "create")
        {
            if (existing is not null || !app.Configuration.GetValue<bool>($"McpIdentity:WorkloadClients:{id}"))
                throw new InvalidOperationException("Client already exists or operator marker missing.");
            await manager.CreateAsync(Descriptor(id, ReadSecret(),
                app.Configuration.GetSection("McpIdentity:Provision:Scopes").Get<string[]>() ?? [],
                McpResourceBoundary.Resource(app.Configuration, McpResourceKind.Workload)));
        }
        else
        {
            if (existing is null || !await manager.HasClientTypeAsync(existing, ClientTypes.Confidential))
                throw new InvalidOperationException("Dedicated client not found.");
            var applicationId = await manager.GetIdAsync(existing) ?? throw new InvalidOperationException("Client ID unavailable.");
            if (operation == "rotate")
            {
                if (!await manager.HasPermissionAsync(existing, Permissions.Endpoints.Token))
                    throw new InvalidOperationException("Revoked client cannot rotate.");
                var secret = ReadSecret();
                ValidateSecret(secret);
                await manager.UpdateAsync(existing, secret);
            }
            else
            {
                var descriptor = new OpenIddictApplicationDescriptor();
                await manager.PopulateAsync(descriptor, existing);
                descriptor.Permissions.Clear();
                await manager.UpdateAsync(existing, descriptor);
            }
            await tokens.RevokeByApplicationIdAsync(applicationId);
        }
        return true;
    }

    private static string ReadSecret() => Environment.GetEnvironmentVariable("McpIdentity__Provision__ClientSecret") ??
        throw new InvalidOperationException("Supply the secret through operator environment only.");

    private static void ValidateSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length is < 43 or > 256)
            throw new InvalidOperationException("Use a generated secret with at least 256 bits of entropy.");
    }
}
