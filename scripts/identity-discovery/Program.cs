using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
bool releaseMigration = args.SequenceEqual(new[] { "--release-migration" });
bool canonical = args.SequenceEqual(new[] { "--canonical-fixture" });
bool prepareMigration = args.SequenceEqual(new[] { "--migration-prepare" });
bool rehearseMigration = args.SequenceEqual(new[] { "--migration-rehearsal" });
bool authorization = args.SequenceEqual(new[] { "--authorization-fixture" });
bool identityChange = args.SequenceEqual(new[] { "--identity-change-fixture" });
if (args.Length != 0 && !canonical && !prepareMigration && !rehearseMigration && !authorization && !identityChange && !releaseMigration)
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
const string baselineMigration = "20261209072319_ContentLanguages";
const string identityMigration = "20261211200000_VerifiedIdentityStorage";
const string directClassMigration = "20261212120000_DirectProgramClass";
const string syllabusMigration = "20261212130000_ClassOwnedSyllabus";
const string programFeesMigration = "20261212140000_ProgramFeePlans";
const string publicCatalogMigration = "20261212150000_ProgramPublicCatalog";
if (identityChange)
{
    // The historical authorization tests intentionally run at the 56-migration
    // baseline. Hard-delete validates the current relational model, so upgrade
    // only this restored synthetic database before exercising it.
    await using (var restored = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options))
    {
        await using var guard = new NpgsqlConnection(connection);
        await guard.OpenAsync();
        await using var check = new NpgsqlCommand("""
            SELECT current_database()='tobe_identity_restore_fixture'
                AND current_user='postgres'
                AND (SELECT count(*) FROM public."Users")=14
                AND to_regclass('public."IdentityChangeRequests"') IS NULL
                AND to_regclass('public."VerifiedUserPhones"') IS NULL
                AND to_regclass('public."IX_Users_Phone"') IS NULL
            """, guard);
        if (await check.ExecuteScalarAsync() is not true)
            throw new InvalidOperationException("Expected restored authorization fixture before registered migrations.");
        var registered = restored.Database.GetMigrations().ToArray();
        var restoredApplied = (await restored.Database.GetAppliedMigrationsAsync()).ToArray();
        if (restoredApplied.Length != 56 || restoredApplied[^1] != baselineMigration
            || !registered.SequenceEqual(restoredApplied.Concat(new[] { identityMigration, directClassMigration, syllabusMigration, programFeesMigration, publicCatalogMigration })))
            throw new InvalidOperationException("Unexpected restored fixture migration inventory.");
        if (restored.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Restored fixture current EF model differs from snapshot.");

        await restored.GetService<IMigrator>().MigrateAsync(publicCatalogMigration);
        if (!(await restored.Database.GetAppliedMigrationsAsync()).SequenceEqual(registered))
            throw new InvalidOperationException("Restored fixture did not reach current registered migration head.");
        Console.WriteLine("RESTORED_FIXTURE_CURRENT_SCHEMA_COMPLETE");
    }
    await IdentityChangeFixture.RunAsync(connection);
    await ClassPlanningFixture.RunAsync(connection, publicCatalogMigration);
    await LegacyFeeCutoverFixture.RunAsync(connection);
    return;
}
if (authorization)
{
    await AuthorizationFixture.RunAsync(connection);
    return;
}
if (releaseMigration)
{
    await using var releaseDb = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
    var baselineApplied = (await releaseDb.Database.GetAppliedMigrationsAsync()).ToArray();
    var registered = releaseDb.Database.GetMigrations().ToArray();
    var expectedBaseline = registered.Where(m => string.CompareOrdinal(m, baselineMigration) <= 0).ToArray();
    if (baselineApplied.Length != 56 || baselineApplied[^1] != baselineMigration
        || !baselineApplied.SequenceEqual(expectedBaseline))
        throw new InvalidOperationException("Unexpected identity fixture baseline migration sequence.");
    if (!registered.SequenceEqual(baselineApplied.Concat(new[] { identityMigration, directClassMigration, syllabusMigration, programFeesMigration, publicCatalogMigration })))
        throw new InvalidOperationException("Unexpected registered migrations after identity baseline; review the migration validation inventory.");
    if (releaseDb.Database.HasPendingModelChanges())
        throw new InvalidOperationException("EF model differs from snapshot; migration validation cannot proceed.");
    await using var checkDb = new NpgsqlConnection(connection);
    await checkDb.OpenAsync();
    async Task<bool> Check(string sql)
    {
        await using var check = new NpgsqlCommand(sql,checkDb);
        return await check.ExecuteScalarAsync() is true;
    }
    if (!await Check("""SELECT current_database()='tobe_identity_fixture' AND NOT EXISTS (SELECT 1 FROM public."Users")"""))
        throw new InvalidOperationException("Release migration must use the empty disposable fixture.");
    var migrator = releaseDb.GetService<IMigrator>();
    await migrator.MigrateAsync(identityMigration);
    if (!await Check("""
        SELECT to_regclass('public."IdentityChangeRequests"') IS NOT NULL
           AND to_regclass('public."VerifiedUserPhones"') IS NOT NULL
           AND to_regclass('public."IX_Users_Email"') IS NOT NULL
           AND to_regclass('public."IX_Users_Phone"') IS NOT NULL
           AND (SELECT count(*) FROM pg_constraint WHERE conrelid='public."Users"'::regclass
                AND conname IN ('CK_Users_Email_CanonicalShape','CK_Users_Phone_E164Shape') AND convalidated)=2
           AND (SELECT count(*) FROM pg_constraint WHERE contype='f' AND confrelid='public."Users"'::regclass)=38
        """) || (await releaseDb.Database.GetAppliedMigrationsAsync()).Last() != identityMigration)
        throw new InvalidOperationException("Release migration did not install expected storage.");
    // Exercise the new registered migration separately, with populated legacy data.
    // The helper rolls back only the direct-class migration and cleans its fixture rows.
    await DirectProgramClassFixture.RunAsync(releaseDb, checkDb, identityMigration, directClassMigration, syllabusMigration, programFeesMigration, publicCatalogMigration);
    await migrator.MigrateAsync(baselineMigration);
    if (!await Check("""
        SELECT to_regclass('public."IdentityChangeRequests"') IS NULL
           AND to_regclass('public."VerifiedUserPhones"') IS NULL
           AND to_regclass('public."IX_Users_Phone"') IS NULL
           AND to_regclass('public."IX_Users_Email"') IS NOT NULL
           AND (SELECT count(*) FROM pg_constraint WHERE contype='f' AND confrelid='public."Users"'::regclass)=35
        """) || !(await releaseDb.Database.GetAppliedMigrationsAsync()).SequenceEqual(baselineApplied))
        throw new InvalidOperationException("Release migration rollback changed baseline.");
    Console.WriteLine("T08_REGISTERED_MIGRATION_UP_DOWN_COMPLETE");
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
var migrations = db.Database.GetMigrations().Where(m => string.CompareOrdinal(m, baselineMigration) <= 0).ToArray();
if (migrations.Length != 56)
    throw new InvalidOperationException($"Unexpected migration count: {migrations.Length} (expected 56 at audit baseline).");
if (db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("Existing model differs from snapshot. Do not suppress the pending-model guard; investigate baseline drift.");
await db.GetService<IMigrator>().MigrateAsync(baselineMigration);
var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
if (!applied.SequenceEqual(migrations))
    throw new InvalidOperationException("Applied migration sequence mismatch.");
Console.WriteLine($"MIGRATION_FIXTURE_COMPLETE: {applied.Length} migrations");
