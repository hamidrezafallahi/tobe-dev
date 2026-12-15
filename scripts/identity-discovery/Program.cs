using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Tobe.LegacyFees;
using LanguageInstitute.Infrastructure;
using LanguageInstitute.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;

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
bool freshFinal = args.SequenceEqual(new[] { "--fresh-final-schema-fixture" });
if (args.Length != 0 && !canonical && !prepareMigration && !rehearseMigration && !authorization && !identityChange && !releaseMigration && !freshFinal)
    throw new InvalidOperationException("Unknown fixture mode.");
var connection = new NpgsqlConnectionStringBuilder
{
    Host = "127.0.0.1", Port = port, Database = freshFinal ? "tobe_identity_fresh_fixture" : authorization || identityChange ? "tobe_identity_restore_fixture" : "tobe_identity_fixture",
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
if (freshFinal)
{
    await using var old = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
    await ReviewedCutover.InitializeEmptyFinalSchemaAsync(old, "127.0.0.1", port, "tobe_identity_fresh_fixture");

    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        EnvironmentName = Environments.Staging, Args = []
    });
    builder.Configuration["ConnectionStrings:DefaultConnection"] = connection;
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    using var host = builder.Build();
    // Exercise the real startup path, not EnsureCreated or a hand-built context.
    await DatabaseInitializer.InitializeAsync(host.Services);
    await using var scope = host.Services.CreateAsyncScope();
    var final = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await ProgramSchemaCompatibility.RequireFinalCompatibleAsync(final);
    if (final is not FinalProgramDbContext ||
        !await final.CourseClasses.AnyAsync(c => c.ProgramId != null && c.PlannedSessionCount > 0) ||
        final.Model.FindEntityType(typeof(LanguageInstitute.Domain.Entities.Course)) is not null ||
        final.Model.FindEntityType(typeof(LanguageInstitute.Domain.Entities.CoursePublicProfile)) is not null ||
        (await final.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("Fresh final schema did not support actual runtime startup.");
    Console.WriteLine("PC06E_FRESH_FINAL_STARTUP_COMPLETE");
    return;
}
const string baselineMigration = "20261209072319_ContentLanguages";
const string verifiedMigration = "20261211200000_VerifiedIdentityStorage";
const string usernameMigration = "20261212134500_UserLoginIdentity";
const string sharedMigration = "20261212135000_SharedUserContacts";
const string finalMigration = "20261212140000_OptionalUserEmail";
const string directClassMigration = "20261213100000_DirectProgramClass";
const string syllabusMigration = "20261213110000_ClassOwnedSyllabus";
const string programFeesMigration = "20261213120000_ProgramFeePlans";
const string publicCatalogMigration = "20261213130000_ProgramPublicCatalog";
const string archiveMigration = "20261213140000_LegacyCourseArchive";
const string studioArticleMigration = "20261213150000_StudioArticleIntegration";
const string studioLifecycleMigration = "20261213160000_StudioArticleLifecycle";
string[] releaseMigrations = [verifiedMigration, usernameMigration, sharedMigration, finalMigration,
    directClassMigration, syllabusMigration, programFeesMigration, publicCatalogMigration, archiveMigration, studioArticleMigration, studioLifecycleMigration];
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
            || !registered.SequenceEqual(restoredApplied.Concat(releaseMigrations)))
            throw new InvalidOperationException("Unexpected restored fixture migration inventory.");
        if (restored.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Restored fixture current EF model differs from snapshot.");

        await restored.GetService<IMigrator>().MigrateAsync(studioLifecycleMigration);
        if (!(await restored.Database.GetAppliedMigrationsAsync()).SequenceEqual(registered))
            throw new InvalidOperationException("Restored fixture did not reach current registered migration head.");
        Console.WriteLine("RESTORED_FIXTURE_CURRENT_SCHEMA_COMPLETE");
    }
    await IdentityChangeFixture.RunAsync(connection);
    await ClassPlanningFixture.RunAsync(connection, studioLifecycleMigration);
    await LegacyFeeCutoverFixture.RunAsync(connection);
    await ReviewedCutoverFixture.RunAsync(connection);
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
    if (baselineApplied.Length != 56 || baselineApplied[^1] != baselineMigration)
        throw new InvalidOperationException("Unexpected release migration baseline.");
    if (!releaseDb.Database.GetMigrations().SequenceEqual(baselineApplied.Concat(releaseMigrations)))
        throw new InvalidOperationException("Unexpected registered release migration inventory.");
    if (releaseDb.Database.HasPendingModelChanges())
        throw new InvalidOperationException("Release EF model differs from snapshot.");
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
    async Task Execute(string sql)
    {
        await using var cmd = new NpgsqlCommand(sql,checkDb);
        await cmd.ExecuteNonQueryAsync();
    }
    // Real registered migrations on populated baseline, including active, inactive and deleted users
    // and a dependent refresh-session row. Never use live credentials/data.
    await Execute("""
        INSERT INTO public."Roles" ("Name","CreatedAt","IsActive","IsDeleted") VALUES ('tiv2-legacy',now(),true,false);
        INSERT INTO public."Users" ("Email","FullName","Phone","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
        SELECT email,'Legacy fixture',phone,'synthetic-hash',"Id",now(),active,deleted
        FROM public."Roles" CROSS JOIN (VALUES
          ('legacy-active@example.invalid','+12025550124',true,false),
          ('legacy-inactive@example.invalid',NULL,false,false),
          ('legacy-deleted@example.invalid','+12025550125',false,true)
        ) AS f(email,phone,active,deleted) WHERE "Name"='tiv2-legacy';
        INSERT INTO public."RefreshTokens" ("UserId","Token","ExpiryDate","CreatedAt","IsActive","IsDeleted","IsRevoked")
        SELECT "Id",'synthetic-session-digest',now()+interval '1 day',now(),true,false,false
        FROM public."Users" WHERE "Email"='legacy-active@example.invalid';
        INSERT INTO public."Users" ("Email","FullName","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
        SELECT 'NONCANONICAL@example.invalid','Dirty legacy fixture','synthetic-hash',"Id",now(),true,false
        FROM public."Roles" WHERE "Name"='tiv2-legacy';
        """);
    bool dirtyRejected=false;
    try { await migrator.MigrateAsync(verifiedMigration); }
    catch (PostgresException ex) when (ex.SqlState=="23514") { dirtyRejected=true; }
    if (!dirtyRejected || !await Check("""SELECT to_regclass('public."IX_Users_Phone"') IS NULL AND (SELECT count(*) FROM public."Users")=4"""))
        throw new InvalidOperationException("Dirty baseline did not fail safely without partial changes.");
    // Only the synthetic invalid fixture is removed. Operators must review and resolve dirty real data separately.
    await Execute("""DELETE FROM public."Users" WHERE "Email"='NONCANONICAL@example.invalid'""");
    async Task<string> LegacyDigest()
    {
        await using var cmd=new NpgsqlCommand("""
            SELECT md5(coalesce((SELECT string_agg(row_to_json(u)::text,'|' ORDER BY u."Id") FROM
                (SELECT "Id","Email","FullName","Phone","PasswordHash","RoleId","IsActive","IsDeleted" FROM public."Users") u),'')) ||
                md5(coalesce((SELECT string_agg(row_to_json(t)::text,'|' ORDER BY t."Id") FROM public."RefreshTokens" t),''))
            """,checkDb);
        return (string)(await cmd.ExecuteScalarAsync())!;
    }
    var before=await LegacyDigest();
    await migrator.MigrateAsync(finalMigration);
    if (before!=await LegacyDigest() || !await Check("""
        SELECT count(*)=3 AND bool_and("Username" IS NULL AND "IsForeignNational" IS NULL) FROM public."Users"
        """))
        throw new InvalidOperationException("Populated migration changed legacy identities or sessions.");
    Console.WriteLine("TIV2_POPULATED_MIGRATION_PRESERVES_LEGACY_ROWS");
    if (!await Check("""
        SELECT to_regclass('public."IdentityChangeRequests"') IS NOT NULL
           AND to_regclass('public."VerifiedUserPhones"') IS NOT NULL
           AND to_regclass('public."IX_Users_Email"') IS NOT NULL
           AND to_regclass('public."IX_Users_Phone"') IS NOT NULL
           AND (SELECT count(*) FROM pg_constraint WHERE conrelid='public."Users"'::regclass
                AND conname IN ('CK_Users_Email_CanonicalShape','CK_Users_Phone_E164Shape') AND convalidated)=2
           AND (SELECT count(*) FROM pg_constraint WHERE contype='f' AND confrelid='public."Users"'::regclass)=38
        """) || (await releaseDb.Database.GetAppliedMigrationsAsync()).Last() != finalMigration)
        throw new InvalidOperationException("Release migration did not install expected storage.");
    if (!await Check("""
        SELECT to_regclass('public."IX_Users_Username"') IS NOT NULL
           AND (SELECT count(*) FROM pg_attribute WHERE attrelid='public."Users"'::regclass
                AND attname IN ('Username','IsForeignNational') AND NOT attisdropped)=2
        """)) throw new InvalidOperationException("Login identity schema missing.");
    if (!await Check("""
        SELECT EXISTS (SELECT 1 FROM pg_index i JOIN pg_class x ON x.oid=i.indexrelid
                WHERE x.relname='IX_Users_Email' AND i.indisunique AND i.indpred IS NOT NULL)
           AND EXISTS (SELECT 1 FROM pg_index i JOIN pg_class x ON x.oid=i.indexrelid
                WHERE x.relname='IX_Users_Phone' AND NOT i.indisunique AND i.indpred IS NOT NULL)
        """)) throw new InvalidOperationException("Shared contact indexes not installed.");
    // Test the actual registered migration on disposable rows, then roll them back.
    await using (var tx=await checkDb.BeginTransactionAsync())
    {
        async Task Run(string sql)
        {
            await using var cmd=new NpgsqlCommand(sql,checkDb,tx);
            await cmd.ExecuteNonQueryAsync();
        }
        await Run("""
            INSERT INTO public."Roles" ("Name","CreatedAt","IsActive","IsDeleted") VALUES ('tiv2-fixture',now(),true,false);
            INSERT INTO public."Users" ("Email","FullName","Phone","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
            SELECT email,'Synthetic fixture','+12025550123','fixture',"Id",now(),NOT deleted,deleted
            FROM public."Roles" CROSS JOIN (VALUES ('contact@example.invalid',true),('contact@example.invalid',false),('sibling@example.invalid',false)) AS f(email,deleted)
            WHERE "Name"='tiv2-fixture';
            """);
        await Run("""
            INSERT INTO public."Users" ("Email","Username","IsForeignNational","FullName","Phone","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
            SELECT NULL, username,true,'Synthetic fixture','+12025550123','fixture',"Id",now(),true,false
            FROM public."Roles" CROSS JOIN (VALUES ('fixture.one'),('fixture.two')) AS f(username)
            WHERE "Name"='tiv2-fixture';
            """);
        await Run("SAVEPOINT missing_identity");
        bool missingIdentityRejected=false;
        try { await Run("""
            INSERT INTO public."Users" ("Email","FullName","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
            SELECT NULL,'Synthetic fixture','fixture',"Id",now(),true,false
            FROM public."Roles" WHERE "Name"='tiv2-fixture';
            """); }
        catch(PostgresException e) when(e.SqlState=="23514" && e.ConstraintName=="CK_Users_LoginIdentityPresent") { missingIdentityRejected=true; }
        await Run("ROLLBACK TO SAVEPOINT missing_identity");
        if(!missingIdentityRejected) throw new InvalidOperationException("Missing login identity was not rejected.");
        await Run("SAVEPOINT duplicate_email");
        bool rejected=false;
        try { await Run("""
            INSERT INTO public."Users" ("Email","FullName","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
            SELECT 'contact@example.invalid','Synthetic fixture','fixture',"Id",now(),false,false
            FROM public."Roles" WHERE "Name"='tiv2-fixture';
            """); }
        catch(PostgresException e) when(e.SqlState=="23505" && e.ConstraintName=="IX_Users_Email") { rejected=true; }
        await Run("ROLLBACK TO SAVEPOINT duplicate_email");
        if(!rejected) throw new InvalidOperationException("Live email duplicate was not rejected.");
        await tx.RollbackAsync();
    }
    // Test PC migrations starting from the exact published TIV2 schema, then return to it.
    await DirectProgramClassFixture.RunAsync(releaseDb, checkDb, finalMigration, directClassMigration, syllabusMigration, programFeesMigration, publicCatalogMigration, archiveMigration);
    if (before != await LegacyDigest() || (await releaseDb.Database.GetAppliedMigrationsAsync()).Last() != finalMigration)
        throw new InvalidOperationException("PC migration rehearsal changed TIV2 identity data or migration head.");
    Console.WriteLine("PC04AR_TIV2_AND_PC_MIGRATION_PARITY_COMPLETE");
    await StudioArticleMigrationFixture.RunAsync(releaseDb, checkDb, finalMigration, archiveMigration, studioArticleMigration, studioLifecycleMigration);
    if (before != await LegacyDigest() || (await releaseDb.Database.GetAppliedMigrationsAsync()).Last() != finalMigration)
        throw new InvalidOperationException("Studio article migration rehearsal changed TIV2 identity data or migration head.");
    async Task RequireRollbackGuard(string target,string expectedCurrent,string check)
    {
        bool blocked=false;
        try { await migrator.MigrateAsync(target); }
        catch(PostgresException e) when(e.SqlState=="P0001") { blocked=true; }
        if(!blocked || (await releaseDb.Database.GetAppliedMigrationsAsync()).Last()!=expectedCurrent || !await Check(check))
            throw new InvalidOperationException("Rollback guard failed or changed persisted synthetic data.");
    }
    await Execute("""
        INSERT INTO public."Users" ("Email","Username","IsForeignNational","FullName","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
        SELECT NULL,'rollback.fixture',true,'Synthetic guard','fixture',"Id",now(),true,false
        FROM public."Roles" WHERE "Name"='tiv2-legacy';
        """);
    await RequireRollbackGuard(sharedMigration,finalMigration,
        """SELECT EXISTS(SELECT 1 FROM public."Users" WHERE "Username"='rollback.fixture' AND "Email" IS NULL)""");
    await Execute("""DELETE FROM public."Users" WHERE "Username"='rollback.fixture'""");
    await migrator.MigrateAsync(sharedMigration);
    if (!await Check("""
        SELECT attnotnull FROM pg_attribute WHERE attrelid='public."Users"'::regclass AND attname='Email'
        """)) throw new InvalidOperationException("Optional email rollback did not restore NOT NULL.");
    await Execute("""
        INSERT INTO public."Users" ("Email","FullName","Phone","PasswordHash","RoleId","CreatedAt","IsActive","IsDeleted")
        SELECT 'rollback-shared@example.invalid','Synthetic guard','+12025550124','fixture',"Id",now(),true,false
        FROM public."Roles" WHERE "Name"='tiv2-legacy';
        """);
    await RequireRollbackGuard(usernameMigration,sharedMigration,
        """SELECT count(*)=2 FROM public."Users" WHERE "Phone"='+12025550124'""");
    await Execute("""DELETE FROM public."Users" WHERE "Email"='rollback-shared@example.invalid'""");
    await migrator.MigrateAsync(usernameMigration);
    if (!await Check("""
        SELECT count(*)=2 FROM pg_index i JOIN pg_class x ON x.oid=i.indexrelid
        WHERE x.relname IN ('IX_Users_Email','IX_Users_Phone') AND i.indisunique
        """)) throw new InvalidOperationException("Shared contact rollback did not restore old unique indexes.");
    await Execute("""
        UPDATE public."Users" SET "Username"='rollback.fixture',"IsForeignNational"=true
        WHERE "Email"='legacy-active@example.invalid';
        """);
    await RequireRollbackGuard(verifiedMigration,usernameMigration,
        """SELECT EXISTS(SELECT 1 FROM public."Users" WHERE "Username"='rollback.fixture' AND "IsForeignNational"=true)""");
    await Execute("""
        UPDATE public."Users" SET "Username"=NULL,"IsForeignNational"=NULL
        WHERE "Email"='legacy-active@example.invalid';
        """);
    Console.WriteLine("TIV2_DESTRUCTIVE_ROLLBACK_GUARDS_COMPLETE");
    await migrator.MigrateAsync(verifiedMigration);
    if (!await Check("""SELECT to_regclass('public."IX_Users_Username"') IS NULL"""))
        throw new InvalidOperationException("Login identity rollback failed.");
    await migrator.MigrateAsync(baselineMigration);
    if (!await Check("""
        SELECT to_regclass('public."IdentityChangeRequests"') IS NULL
           AND to_regclass('public."VerifiedUserPhones"') IS NULL
           AND to_regclass('public."IX_Users_Phone"') IS NULL
           AND to_regclass('public."IX_Users_Email"') IS NOT NULL
           AND (SELECT count(*) FROM pg_constraint WHERE contype='f' AND confrelid='public."Users"'::regclass)=35
        """) || !(await releaseDb.Database.GetAppliedMigrationsAsync()).SequenceEqual(baselineApplied))
        throw new InvalidOperationException("Release migration rollback changed baseline.");
    if (before != await LegacyDigest())
        throw new InvalidOperationException("Rollback changed legacy data or sessions.");
    // Restore the empty baseline for the subsequent historical dirty-data rehearsal.
    await Execute("""
        DELETE FROM public."RefreshTokens" WHERE "Token"='synthetic-session-digest';
        DELETE FROM public."Users" WHERE "RoleId" IN (SELECT "Id" FROM public."Roles" WHERE "Name"='tiv2-legacy');
        DELETE FROM public."Roles" WHERE "Name"='tiv2-legacy';
        """);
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
