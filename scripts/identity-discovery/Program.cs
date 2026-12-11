using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

// Operator read-only mode is separate from disposable fixture credentials and mutation modes.
if (args.SequenceEqual(new[] { "--operator-audit" }))
{
    try { await OperatorAudit.RunOperatorAsync(); }
    catch (Exception) { Console.Error.WriteLine("Read-only audit failed; no complete report produced. Check isolated target, grants, schema and limits."); Environment.ExitCode=1; }
    return;
}
// Fixture runner only; never use application config, hosted services or a supplied connection string.
if (!int.TryParse(Environment.GetEnvironmentVariable("TOBE_FIXTURE_PG_PORT"), out var port)
    || port < 1 || port > 65535)
    throw new InvalidOperationException("Missing isolated fixture port.");
var password = Environment.GetEnvironmentVariable("TOBE_FIXTURE_PG_PASSWORD");
if (string.IsNullOrEmpty(password) || password.Length != 48 || !password.All(Uri.IsHexDigit))
    throw new InvalidOperationException("Missing generated fixture password.");
bool canonical = args.SequenceEqual(new[] { "--canonical-fixture" });
bool prepareMigration = args.SequenceEqual(new[] { "--migration-prepare" });
bool rehearseMigration = args.SequenceEqual(new[] { "--migration-rehearsal" });
bool authorization = args.SequenceEqual(new[] { "--authorization-fixture" });
bool identityChange = args.SequenceEqual(new[] { "--identity-change-fixture" });
if (args.Length != 0 && !canonical && !prepareMigration && !rehearseMigration && !authorization && !identityChange)
    throw new InvalidOperationException("Unknown fixture mode.");
var connection = new NpgsqlConnectionStringBuilder
{
    Host = "127.0.0.1", Port = port, Database = authorization || identityChange ? "tobe_identity_restore_fixture" : "tobe_identity_fixture",
    Username = canonical ? "audit_reader" : "postgres", Password = password, SslMode = SslMode.Disable,
    Timeout = 5, CommandTimeout = 120, IncludeErrorDetail = false
}.ConnectionString;
if (canonical)
{
    CanonicalFixture.CheckContract();
    await CanonicalFixture.CheckDatabaseAsync(connection);
    return;
}
if (prepareMigration || rehearseMigration)
{
    if (prepareMigration) await MigrationRehearsal.PrepareAsync(connection);
    else await MigrationRehearsal.RehearseAsync(connection);
    return;
}
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
if (identityChange)
{
    await IdentityChangeFixture.RunAsync(connection);
    return;
}
if (authorization)
{
    await AuthorizationFixture.RunAsync(connection);
    return;
}
await using (var guard = new NpgsqlConnection(connection))
{
    await guard.OpenAsync();
    await using var check = new NpgsqlCommand(
        "SELECT current_database()='tobe_identity_fixture' AND NOT EXISTS (SELECT 1 FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind IN ('r','p','v','m','f'))", guard);
    if (await check.ExecuteScalarAsync() is not true)
        throw new InvalidOperationException("Fixture database is not empty or name does not match.");
}
await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
var migrations = db.Database.GetMigrations().ToArray();
if (migrations.Length != 56)
    throw new InvalidOperationException($"Unexpected migration count: {migrations.Length} (expected 56 at audit baseline).");
if (db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("Existing model differs from snapshot. Do not suppress the pending-model guard; investigate baseline drift.");
await db.Database.MigrateAsync();
var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
if (!applied.SequenceEqual(migrations))
    throw new InvalidOperationException("Applied migration sequence mismatch.");
Console.WriteLine($"MIGRATION_FIXTURE_COMPLETE: {applied.Length} migrations");
