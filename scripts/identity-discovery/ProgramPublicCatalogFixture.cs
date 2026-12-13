using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

internal static class ProgramPublicCatalogFixture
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
        const string digest = """SELECT md5(jsonb_agg(to_jsonb(p) ORDER BY "Id")::text) FROM public."Programs" p""";
        var before = await Scalar(digest);
        var history = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (history.Last() != prior) throw new InvalidOperationException("Unexpected PC04A migration baseline.");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migration);
        if (await Scalar("""SELECT count(*)=1 AND bool_and(NOT "PublicIsPublished" AND "PublicLanguage" IS NULL AND "PublicSortOrder"=0) FROM public."Programs" """) is not true)
            throw new InvalidOperationException("Existing program was implicitly published.");
        await Execute("""UPDATE public."Programs" SET "PublicLanguage"='English', "PublicDescription"='Reviewed synthetic content', "PublicIsPublished"=true WHERE "Id"=910001""");
        try
        {
            await migrator.MigrateAsync(prior);
            throw new InvalidOperationException("Unsafe public catalog rollback succeeded.");
        }
        catch (PostgresException ex) when (ex.SqlState == "P0001" && ex.MessageText.Contains("Program public profile data exists", StringComparison.Ordinal))
        {
            Console.WriteLine("PC04A_PUBLIC_PROFILE_ROLLBACK_GUARD_REJECTED");
        }
        if (await Scalar("""SELECT "PublicDescription"='Reviewed synthetic content' AND "PublicIsPublished" FROM public."Programs" WHERE "Id"=910001""") is not true
            || !(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history.Append(migration)))
            throw new InvalidOperationException("Rejected rollback lost profile or history.");
        await Execute("""UPDATE public."Programs" SET "PublicLanguage"=NULL, "PublicDescription"=NULL, "PublicIsPublished"=false WHERE "Id"=910001""");
        await migrator.MigrateAsync(prior);
        if (!Equals(before, await Scalar(digest)) || !(await db.Database.GetAppliedMigrationsAsync()).SequenceEqual(history))
            throw new InvalidOperationException("Public profile downgrade changed legacy program/history.");
        Console.WriteLine("PC04A_PUBLIC_CATALOG_MIGRATION_UP_DOWN_COMPLETE");
    }
}
