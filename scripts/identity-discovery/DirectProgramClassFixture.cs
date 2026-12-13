using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

internal static class DirectProgramClassFixture
{
    // Fixed synthetic IDs are only used in the guarded disposable database.
    public static async Task RunAsync(AppDbContext db, NpgsqlConnection sql,
        string identityMigration, string directMigration, string syllabusMigration, string programFeesMigration, string publicCatalogMigration, string archiveMigration)
    {
        async Task Execute(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            await cmd.ExecuteNonQueryAsync();
        }

        async Task Check(string statement, string message)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            if (await cmd.ExecuteScalarAsync() is not true)
                throw new InvalidOperationException("Direct program-class migration: " + message);
        }

        async Task<string> LegacyDigest(bool expanded)
        {
            var projection = expanded
                ? """to_jsonb(c) - 'ProgramId' - 'PlannedSessionCount' - 'SessionDurationMinutes'"""
                : "to_jsonb(c)";
            await using var cmd = new NpgsqlCommand($"""
                SELECT md5(jsonb_agg({projection} ORDER BY c."Id")::text)
                FROM public."CourseClasses" c
                WHERE c."Id" BETWEEN 910001 AND 910003
                """, sql);
            return (string)(await cmd.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("Missing legacy classes."));
        }

        await Check("""
            SELECT current_database()='tobe_identity_fixture'
                AND (SELECT count(*) FROM public."Users")=3
                AND (SELECT count(*) FROM public."Users" u JOIN public."Roles" r ON r."Id"=u."RoleId" WHERE r."Name"='tiv2-legacy')=3
                AND NOT EXISTS (SELECT 1 FROM public."Programs")
                AND NOT EXISTS (SELECT 1 FROM public."Courses")
                AND NOT EXISTS (SELECT 1 FROM public."CourseClasses")
            """, "fixture is not empty or not the disposable database.");

        await Execute("""
            INSERT INTO public."AcademicTerms"
              ("Id","Name","Code","StartDate","EndDate","Status","CreatedAt","IsActive","IsDeleted")
            VALUES (910001,'Synthetic PC-01','PC01FIXTURE','2026-01-01','2026-12-31','Open',now() AT TIME ZONE 'UTC',true,false);
            INSERT INTO public."Programs" ("Id","Name","Code","CreatedAt","IsActive","IsDeleted")
            VALUES (910001,'Synthetic teens','PC01FIXTURE',now() AT TIME ZONE 'UTC',true,false);
            INSERT INTO public."Courses"
              ("Id","ProgramId","Name","LevelCode","DefaultCapacity","DefaultSessionCount","DefaultDurationMinutes","CreatedAt","IsActive","IsDeleted")
            VALUES
              (910001,910001,'Synthetic A1','A1',8,24,90,now() AT TIME ZONE 'UTC',true,false),
              (910002,910001,'Synthetic A2','A2',6,NULL,60,now() AT TIME ZONE 'UTC',true,false);
            UPDATE public."Courses" SET "SyllabusSummary"='Synthetic syllabus A1' WHERE "Id"=910001;
            INSERT INTO public."CourseClasses"
              ("Id","Title","Level","Capacity","TermId","CourseId","DeliveryMode","Format","CreatedAt","IsActive","IsDeleted")
            VALUES
              (910001,'Legacy A1','A1',8,910001,910001,'Online','Group',now() AT TIME ZONE 'UTC',true,false),
              (910002,'Legacy A2','A2',6,910001,910002,'Online','Group',now() AT TIME ZONE 'UTC',true,false),
              (910003,'Legacy free','B1',4,910001,NULL,'Online','Group',now() AT TIME ZONE 'UTC',true,false);
            """);
        var before = await LegacyDigest(false);
        var priorHistory = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (priorHistory.Last() != identityMigration)
            throw new InvalidOperationException("Unexpected direct-class migration starting point.");

        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(directMigration);
        if (!(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(priorHistory.Append(directMigration)))
            throw new InvalidOperationException("Unexpected direct-class migration history.");
        await Check("""
            SELECT
              (SELECT count(*) FROM public."CourseClasses")=3
              AND EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910001
                AND "ProgramId"=910001 AND "PlannedSessionCount"=24 AND "SessionDurationMinutes"=90 AND "CourseId"=910001)
              AND EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910002
                AND "ProgramId"=910001 AND "PlannedSessionCount" IS NULL AND "SessionDurationMinutes"=60 AND "CourseId"=910002)
              AND EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910003
                AND "ProgramId" IS NULL AND "PlannedSessionCount" IS NULL AND "SessionDurationMinutes" IS NULL AND "CourseId" IS NULL)
              AND EXISTS (SELECT 1 FROM pg_constraint WHERE conname='FK_CourseClasses_Programs_ProgramId'
                AND conrelid='public."CourseClasses"'::regclass AND confrelid='public."Programs"'::regclass
                AND confdeltype='r' AND convalidated)
              AND to_regclass('public."IX_CourseClasses_ProgramId"') IS NOT NULL
              AND to_regclass('public."IdentityChangeRequests"') IS NOT NULL
            """, "backfill, legacy free class, FK, index or identity storage mismatch.");
        if (await LegacyDigest(true) != before)
            throw new InvalidOperationException("Direct-class migration changed legacy class columns.");

        // Exercise the new class-owned syllabus on the same legacy rows before PC-01 rollback.
        await migrator.MigrateAsync(syllabusMigration);
        if (!(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(priorHistory.Append(directMigration).Append(syllabusMigration)))
            throw new InvalidOperationException("Unexpected syllabus migration history.");
        await Check("""
            SELECT (SELECT count(*) FROM public."CourseClasses")=3
              AND EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910001 AND "SyllabusSummary"='Synthetic syllabus A1')
              AND (SELECT count(*) FROM public."CourseClasses" WHERE "Id" IN (910002,910003) AND "SyllabusSummary" IS NULL)=2
              AND EXISTS (SELECT 1 FROM public."Courses" WHERE "Id"=910001 AND "SyllabusSummary"='Synthetic syllabus A1')
            """, "class syllabus copy, nullable legacy rows and original syllabus");
        await Execute("""
            INSERT INTO public."FeePlans" ("Id","CourseId","Title","Amount","Currency","CreatedAt","IsActive","IsDeleted")
            VALUES (910011,910001,'Legacy A1 tariff',1000,'IRR',now() AT TIME ZONE 'UTC',true,false),
                   (910012,910002,'Legacy A2 tariff',2000,'IRR',now() AT TIME ZONE 'UTC',true,false);
            """);
        await ProgramFeeMigrationFixture.RunAsync(db, sql, syllabusMigration, programFeesMigration);
        await Execute("""DELETE FROM public."FeePlans" WHERE "Id" IN (910011,910012)""");
        await migrator.MigrateAsync(programFeesMigration);
        await ProgramPublicCatalogFixture.RunAsync(db, sql, programFeesMigration, publicCatalogMigration);
        await migrator.MigrateAsync(publicCatalogMigration);
        await ReviewedCutoverFixture.CheckSchemaAsync(db, sql, publicCatalogMigration, archiveMigration);
        await migrator.MigrateAsync(syllabusMigration);

        await Execute("""UPDATE public."CourseClasses" SET "SyllabusSummary"='Independent class syllabus' WHERE "Id"=910001""");
        try
        {
            await migrator.MigrateAsync(directMigration);
            throw new InvalidOperationException("Unsafe syllabus rollback unexpectedly succeeded.");
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001"
            && ex.MessageText.Contains("Class-specific syllabus exists", StringComparison.Ordinal))
        {
            Console.WriteLine("PC02B_SYLLABUS_ROLLBACK_GUARD_REJECTED");
        }
        await Check("""
            SELECT EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910001 AND "SyllabusSummary"='Independent class syllabus')
            """, "rejected rollback preserved independent syllabus");
        await Execute("""UPDATE public."CourseClasses" SET "SyllabusSummary"='Synthetic syllabus A1' WHERE "Id"=910001""");
        await migrator.MigrateAsync(directMigration);
        await Check("""
            SELECT NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='public'
                AND table_name='CourseClasses' AND column_name='SyllabusSummary')
            """, "safe syllabus rollback removed only its column");
        if (await LegacyDigest(true) != before
            || !(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(priorHistory.Append(directMigration)))
            throw new InvalidOperationException("Syllabus rollback changed legacy data/history.");
        Console.WriteLine("PC02B_SYLLABUS_MIGRATION_UP_DOWN_COMPLETE");

        // Prove the existing rollback guard refuses to lose independently entered class data.
        await Execute("""UPDATE public."CourseClasses" SET "PlannedSessionCount"=25 WHERE "Id"=910001""");
        try
        {
            await migrator.MigrateAsync(identityMigration);
            throw new InvalidOperationException("Unsafe direct-class rollback unexpectedly succeeded.");
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001"
            && ex.MessageText.Contains("Class-specific program or plan data exists", StringComparison.Ordinal))
        {
            Console.WriteLine("PC01_ROLLBACK_GUARD_REJECTED");
        }
        await Check("""
            SELECT EXISTS (SELECT 1 FROM public."CourseClasses" WHERE "Id"=910001 AND "PlannedSessionCount"=25)
            AND EXISTS (SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261213100000_DirectProgramClass')
            """, "rejected rollback did not preserve the class plan/history.");
        await Execute("""UPDATE public."CourseClasses" SET "PlannedSessionCount"=24 WHERE "Id"=910001""");
        await migrator.MigrateAsync(identityMigration);
        await Check("""
            SELECT NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='public'
                AND table_name='CourseClasses' AND column_name IN ('ProgramId','PlannedSessionCount','SessionDurationMinutes'))
                AND to_regclass('public."IX_CourseClasses_ProgramId"') IS NULL
                AND to_regclass('public."IdentityChangeRequests"') IS NOT NULL
            """, "safe rollback did not restore the previous schema.");
        if (await LegacyDigest(false) != before
            || !(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(priorHistory))
            throw new InvalidOperationException("Safe direct-class rollback changed legacy data/history.");

        // Restore empty catalog for the existing identity migration's rollback and fixtures.
        await Execute("""
            DELETE FROM public."CourseClasses" WHERE "Id" BETWEEN 910001 AND 910003;
            DELETE FROM public."Courses" WHERE "Id" IN (910001,910002);
            DELETE FROM public."Programs" WHERE "Id"=910001;
            DELETE FROM public."AcademicTerms" WHERE "Id"=910001;
            """);
        Console.WriteLine("PC01_REGISTERED_MIGRATION_UP_DOWN_COMPLETE");
    }
}
