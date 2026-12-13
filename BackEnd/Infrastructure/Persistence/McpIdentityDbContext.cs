using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace LanguageInstitute.Infrastructure.Persistence;

// Dedicated OAuth database. Never register OpenIddict on AppDbContext.
public sealed class McpIdentityDbContext(DbContextOptions<McpIdentityDbContext> options) : DbContext(options)
{
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        // Tobe already uses Npgsql legacy timestamps process-wide in AddInfrastructure.
        // Set the same mode before provider initialization in the standalone/design-time host.
        // OpenIddict stores UTC DateTime values and restores UTC kind on read.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        options.UseNpgsql(connectionString);
        options.UseOpenIddict();
    }

    public static string RequireSeparateDatabase(string? identity, string? educational)
    {
        if (string.IsNullOrWhiteSpace(identity) || string.IsNullOrWhiteSpace(educational))
            throw new InvalidOperationException("Explicit McpIdentity and DefaultConnection database connections are required.");
        var oauth = new NpgsqlConnectionStringBuilder(identity);
        var app = new NpgsqlConnectionStringBuilder(educational);
        if (string.IsNullOrWhiteSpace(oauth.Database) || string.IsNullOrWhiteSpace(app.Database) ||
            string.Equals(oauth.Database, app.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("MCP identity must use a separate named database.");
        return identity;
    }
}

public sealed class McpIdentityDesignTimeFactory : IDesignTimeDbContextFactory<McpIdentityDbContext>
{
    public McpIdentityDbContext CreateDbContext(string[] args)
    {
        var connection = McpIdentityDbContext.RequireSeparateDatabase(
            Environment.GetEnvironmentVariable("ConnectionStrings__McpIdentity"),
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection"));
        var options = new DbContextOptionsBuilder<McpIdentityDbContext>();
        McpIdentityDbContext.Configure(options, connection);
        return new(options.Options);
    }
}
