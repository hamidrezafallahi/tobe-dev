using LanguageInstitute.Application.Capabilities.AgentIdentity;

namespace Api.AgentInterface;

public enum McpResourceKind { Unknown, Public, Workload, DelegatedUser }

// Reserved contract. Protected endpoint mapping is deliberately absent until OAuth admission exists.
public static class McpResourceBoundary
{
    public const string PublicPath = "/mcp";
    public const string WorkloadPath = "/mcp/service";
    public const string DelegatedPath = "/mcp/user";
    public const string WorkloadMetadataPath = "/.well-known/oauth-protected-resource/mcp/service";
    public const string DelegatedMetadataPath = "/.well-known/oauth-protected-resource/mcp/user";
    public const string IssuerPath = "/api/mcp-identity/";
    public const string WorkloadPolicy = "TobeMcpWorkload";
    public const string DelegatedPolicy = "TobeMcpDelegated";

    public static McpResourceKind Classify(string? path) => path switch
    {
        PublicPath => McpResourceKind.Public,
        WorkloadPath => McpResourceKind.Workload,
        DelegatedPath => McpResourceKind.DelegatedUser,
        _ => McpResourceKind.Unknown
    };

    // Called even if public MCP is disabled. A configuration flag cannot accidentally enable a reserved resource.
    public static void RequireProtectedResourcesDisabled(IConfiguration config, bool workloadReady = false, bool delegatedReady = false)
    {
        if ((config.GetValue<bool>("AgentInterface:ServiceEnabled") && !workloadReady) ||
            (config.GetValue<bool>("AgentInterface:UserEnabled") && !delegatedReady))
            throw new InvalidOperationException("Protected MCP resources require the OAuth implementation and acceptance gate.");
    }

    public static Uri RequireHttpsOrigin(IConfiguration config)
    {
        if (!Uri.TryCreate(config["AgentInterface:PublicOrigin"], UriKind.Absolute, out var uri) ||
            uri.Scheme != "https" || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.Host.Length == 0)
            throw new InvalidOperationException("AgentInterface:PublicOrigin must be an HTTPS origin.");
        return uri;
    }

    public static string Resource(IConfiguration config, McpResourceKind kind) =>
        new Uri(RequireHttpsOrigin(config), kind switch
        {
            McpResourceKind.Workload => WorkloadPath,
            McpResourceKind.DelegatedUser => DelegatedPath,
            McpResourceKind.Public => PublicPath,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        }).AbsoluteUri;

    // Exact single audience, ordinal comparison: never accept a web JWT audience, origin-only or mixed resources.
    // Only call AFTER cryptographic token validation; this predicate does not authenticate a token.
    public static bool HasExactProtectedAudience(IConfiguration config, McpResourceKind kind, IEnumerable<string> audiences) =>
        (kind is McpResourceKind.Workload or McpResourceKind.DelegatedUser) &&
        audiences.SequenceEqual(new[] { Resource(config, kind) }, StringComparer.Ordinal);

    public static bool IsResourceScope(McpResourceKind kind, string scope) => kind switch
    {
        McpResourceKind.Workload => AgentScopes.IsWorkloadScope(scope),
        McpResourceKind.DelegatedUser => AgentScopes.IsDelegatedScope(scope),
        _ => false
    };
}
