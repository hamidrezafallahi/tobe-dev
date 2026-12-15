using System.Data;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Tobe.LegacyFees;

public static class FeeReportReader
{
    public static async Task<FeeMigrationReport> ReadAsync(AppDbContext db, string expected, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(expected) || db.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new InvalidOperationException("Explicit PostgreSQL database identity required.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path = pg_catalog, public", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL row_security = off", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '60s'", ct);
        await ValidateTargetAsync(db, expected, ct);
        var report = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
        await tx.RollbackAsync(ct);
        return report;
    }

    internal static async Task ValidateTargetAsync(AppDbContext db, string expected, CancellationToken ct)
    {
        var actual = await db.Database.SqlQueryRaw<string>("SELECT current_database() AS \"Value\"").SingleAsync(ct);
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new InvalidOperationException("Database identity mismatch.");
        var registered = db.Database.GetMigrations().ToArray();
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        // B-MCP-07 adds only nullable article receipt columns and their indexes.
        // Explicitly review that additive successor; never accept an arbitrary latest migration.
        string[] reviewedTail = ["20261213140000_LegacyCourseArchive", "20261213150000_StudioArticleIntegration", "20261213160000_StudioArticleLifecycle"];
        if (!registered.SequenceEqual(applied) || !applied.TakeLast(reviewedTail.Length).SequenceEqual(reviewedTail))
            throw new InvalidOperationException("Expected reviewed PC05B and B-MCP-07 schema; report refuses schema drift.");
    }
}
