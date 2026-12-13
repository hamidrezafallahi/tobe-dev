using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

internal static class ProgramFeeMigrationFixture
{
    public static async Task RunAsync(AppDbContext db, NpgsqlConnection sql, string prior, string migration)
    {
        async Task<object?> Scalar(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            return await cmd.ExecuteScalarAsync();
        }
        async Task Execute(string statement)
        {
            await using var cmd = new NpgsqlCommand(statement, sql);
            await cmd.ExecuteNonQueryAsync();
        }
        async Task Check(string statement)
        {
            if (await Scalar(statement) is not true)
                throw new InvalidOperationException("PC03A fee migration check failed: " + statement);
        }
        async Task Reject(string statement, string state)
        {
            try { await Execute(statement); }
            catch (PostgresException ex) when (ex.SqlState == state) { return; }
            throw new InvalidOperationException("PC03A expected database rejection " + state);
        }
        await Check("""SELECT current_database()='tobe_identity_fixture' AND (SELECT count(*) FROM public."FeePlans")=2""");
        const string digest = """SELECT md5(jsonb_agg(to_jsonb(f) ORDER BY "Id")::text) FROM public."FeePlans" f WHERE "Id" IN (910011,910012)""";
        var before = await Scalar(digest);
        var history = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (history.Last() != prior) throw new InvalidOperationException("Unexpected PC03A starting migration.");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migration);
        var expandedDigest = """SELECT md5(jsonb_agg(to_jsonb(f)-'ProgramId' ORDER BY "Id")::text) FROM public."FeePlans" f WHERE "Id" IN (910011,910012)""";
        if (!Equals(before, await Scalar(expandedDigest))) throw new InvalidOperationException("Legacy tariffs changed.");
        await Check("""SELECT count(*)=2 AND count("ProgramId")=0 FROM public."FeePlans" """);
        const string columns = """INSERT INTO public."FeePlans" ("Id","ProgramId","CourseId","TermId","Title","Amount","Currency","CreatedAt","IsActive","IsDeleted") VALUES """;
        await Execute(columns + """(910013,910001,NULL,NULL,'New program',3000,'IRR',now() AT TIME ZONE 'UTC',true,false)""");
        await Execute(columns + """(910014,910001,NULL,910001,'New program term',4000,'IRR',now() AT TIME ZONE 'UTC',true,false)""");
        await Reject(columns + """(910015,910001,NULL,NULL,'Duplicate default',1,'IRR',now() AT TIME ZONE 'UTC',true,false)""", "23505");
        await Reject(columns + """(910015,910001,NULL,910001,'Duplicate term',1,'IRR',now() AT TIME ZONE 'UTC',true,false)""", "23505");
        await Reject(columns + """(910015,910001,910001,NULL,'Mixed scope',1,'IRR',now() AT TIME ZONE 'UTC',true,false)""", "23514");
        await Reject(columns + """(910015,999999,NULL,NULL,'Unknown program',1,'IRR',now() AT TIME ZONE 'UTC',true,false)""", "23503");
        try
        {
            await migrator.MigrateAsync(prior);
            throw new InvalidOperationException("Unsafe program fee rollback succeeded.");
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001" && ex.MessageText.Contains("Program fee plans exist", StringComparison.Ordinal))
        {
            Console.WriteLine("PC03A_FEE_ROLLBACK_GUARD_REJECTED");
        }
        await Check("""SELECT count(*)=2 FROM public."FeePlans" WHERE "ProgramId"=910001""");
        if (!(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history.Append(migration)))
            throw new InvalidOperationException("Failed rollback changed history.");
        // Remove only synthetic new tariffs to rehearse the safe empty-column downgrade.
        await Execute("""DELETE FROM public."FeePlans" WHERE "Id" IN (910013,910014)""");
        await migrator.MigrateAsync(prior);
        if (!Equals(before, await Scalar(digest)) || !(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history))
            throw new InvalidOperationException("Safe fee downgrade changed historical tariffs or migration history.");
        Console.WriteLine("PC03A_PROGRAM_FEE_MIGRATION_UP_DOWN_COMPLETE");
    }
}
