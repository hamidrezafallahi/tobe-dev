using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

internal static class StudioArticleMigrationFixture
{
    // Called only by the isolated release fixture, after PC migration rehearsal has restored the TIV2 head.
    public static async Task RunAsync(AppDbContext db, NpgsqlConnection sql, string prior, string archive, string migration)
    {
        if (sql.Database != "tobe_identity_fixture" || new NpgsqlConnectionStringBuilder(sql.ConnectionString).Host != "127.0.0.1")
            throw new InvalidOperationException("Studio article migration requires the isolated release database.");
        var history = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (history.Last() != prior)
            throw new InvalidOperationException("Unexpected Studio article migration starting point.");

        async Task Execute(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            await cmd.ExecuteNonQueryAsync();
        }
        async Task Check(string statement, string message)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            if (await cmd.ExecuteScalarAsync() is not true)
                throw new InvalidOperationException("Studio article migration: " + message);
        }
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(archive);
        // Ordinary pre-existing article must survive the new nullable fields and later safe rollback.
        await Execute("""
            INSERT INTO public."Articles"
              ("Id","TitleFa","IntroFa","ContentFa","ConclusionFa","Slug","IsPublished","PublishedAt","CreatedAt","IsActive","IsDeleted")
            VALUES (920071,'Legacy fixture title','Legacy intro','Legacy body','Legacy conclusion','studio-legacy-fixture',
                    true, TIMESTAMP '2026-01-02 00:00:00',TIMESTAMP '2026-01-01 00:00:00',true,false);
            """);
        const string legacy = """
            EXISTS (SELECT 1 FROM public."Articles" WHERE "Id"=920071 AND "Slug"='studio-legacy-fixture'
              AND "TitleFa"='Legacy fixture title' AND "IntroFa"='Legacy intro' AND "ContentFa"='Legacy body'
              AND "ConclusionFa"='Legacy conclusion' AND "IsPublished" AND "IsActive" AND NOT "IsDeleted"
              AND "PublishedAt"=TIMESTAMP '2026-01-02 00:00:00' AND "CreatedAt"=TIMESTAMP '2026-01-01 00:00:00')
            """;
        await migrator.MigrateAsync(migration);
        if ((await db.Database.GetAppliedMigrationsAsync()).Last() != migration || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Studio article migration did not reach the current EF head.");
        await Check("SELECT " + legacy + """
             AND EXISTS (SELECT 1 FROM public."Articles" WHERE "Id"=920071 AND "IntegrationClient" IS NULL)
             AND (SELECT count(*) FROM information_schema.columns WHERE table_schema='public'
               AND table_name='Articles' AND column_name LIKE 'Integration%' AND is_nullable='YES')=13
             AND (SELECT count(*) FROM pg_index i JOIN pg_class x ON x.oid=i.indexrelid
               WHERE i.indrelid='public."Articles"'::regclass AND i.indisunique AND i.indisvalid
               AND x.relname LIKE 'IX_Articles_IntegrationClient_%')=4
            """, "legacy article, nullable receipt fields or unique indexes not preserved.");
        // Synthetic receipt only. Prove the rollback guard refuses to destroy a persisted integration binding.
        await Execute("""
            INSERT INTO public."Articles"
              ("Id","TitleFa","IntroFa","ContentFa","ConclusionFa","Slug","IsPublished","CreatedAt","IsActive","IsDeleted",
               "IntegrationClient","IntegrationDraftKey","IntegrationContentId","IntegrationRevision","IntegrationIntentId",
               "IntegrationContentHash","IntegrationRequestHash","IntegrationSnapshotHash","IntegrationDraftVersion")
            VALUES (920072,'Synthetic receipt','Intro','Body','Conclusion','studio-receipt-fixture',false,now(),true,false,
              'workload-fixture','draft-fixture','content-fixture',1,'intent-fixture',repeat('a',64),repeat('b',64),repeat('c',64),1);
            """);
        var blocked = false;
        try { await migrator.MigrateAsync(archive); }
        catch (PostgresException ex) when (ex.SqlState == "P0001" &&
            ex.MessageText.Contains("Studio article receipts exist", StringComparison.Ordinal)) { blocked = true; }
        if (!blocked || (await db.Database.GetAppliedMigrationsAsync()).Last() != migration)
            throw new InvalidOperationException("Studio article rollback guard failed.");
        await Check("""
            SELECT EXISTS (SELECT 1 FROM public."Articles" WHERE "Id"=920072
                AND "IntegrationClient"='workload-fixture' AND "IntegrationDraftKey"='draft-fixture'
                AND "IntegrationSnapshotHash"=repeat('c',64))
            """, "rejected rollback lost the receipt.");
        await Execute("""DELETE FROM public."Articles" WHERE "Id"=920072 AND "Slug"='studio-receipt-fixture'""");
        await migrator.MigrateAsync(archive);
        await Check("SELECT " + legacy + """
            AND NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='public'
                AND table_name='Articles' AND column_name LIKE 'Integration%')
            """, "safe rollback changed ordinary content or retained receipt fields.");
        await Execute("""DELETE FROM public."Articles" WHERE "Id"=920071 AND "Slug"='studio-legacy-fixture'""");
        await migrator.MigrateAsync(prior);
        if (!(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history))
            throw new InvalidOperationException("Studio article migration rehearsal changed earlier migration history.");
        Console.WriteLine("B_MCP_07_STUDIO_ARTICLE_MIGRATION_UP_DOWN_COMPLETE");
    }
}
