using System.Data;
using System.Text.Json;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Tobe.LegacyFees;

if (!args.SequenceEqual(new[] { "--report" }))
{
    Console.Error.WriteLine("Only --report is supported. No operational write or cutover command exists.");
    return 2;
}
var connection = Environment.GetEnvironmentVariable("TOBE_FEE_REPORT_CONNECTION");
var expected = Environment.GetEnvironmentVariable("TOBE_FEE_REPORT_DATABASE");
if (string.IsNullOrWhiteSpace(connection) || string.IsNullOrWhiteSpace(expected))
{
    Console.Error.WriteLine("Set TOBE_FEE_REPORT_CONNECTION and TOBE_FEE_REPORT_DATABASE.");
    return 2;
}
try
{
    AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
    using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    var ct = deadline.Token;
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
    await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
    await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
    await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path = pg_catalog, public", ct);
    await db.Database.ExecuteSqlRawAsync("SET LOCAL row_security = off", ct);
    await db.Database.ExecuteSqlRawAsync("SET LOCAL statement_timeout = '60s'", ct);
    var actual = await db.Database.SqlQueryRaw<string>("SELECT current_database() AS \"Value\"").SingleAsync(ct);
    if (!string.Equals(actual, expected, StringComparison.Ordinal))
        throw new InvalidOperationException("Database identity mismatch.");
    var registered = db.Database.GetMigrations().ToArray();
    var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
    if (!registered.SequenceEqual(applied) || applied.LastOrDefault() != "20261212140000_ProgramFeePlans")
        throw new InvalidOperationException("Expected reviewed PC03A schema; report refuses schema drift.");
    var report = FeeMigrationPlanner.Analyze(await FeeSnapshotReader.ReadAsync(db, ct));
    await tx.RollbackAsync(ct);
    Console.WriteLine(JsonSerializer.Serialize(new { database = actual, fingerprint = FeeMigrationPlanner.Fingerprint(report), report },
        new JsonSerializerOptions { WriteIndented = true }));
    return report.CanPrepare ? 0 : 3;
}
catch (Exception ex)
{
    // No connection strings, SQL details, database rows or credentials in diagnostic logs.
    Console.Error.WriteLine("Fee report failed closed (" + ex.GetType().Name + "). Verify target, SELECT grants and schema.");
    return 2;
}
