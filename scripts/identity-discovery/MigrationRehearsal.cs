using System.Data;
using LanguageInstitute.Application.Common.Identity;
using Npgsql;

internal static class MigrationRehearsal
{
    private static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Migration rehearsal failed: " + name);
    }
    private static async Task<int> Execute(NpgsqlConnection db, NpgsqlTransaction? tx, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, db, tx) { CommandTimeout = 30 };
        return await cmd.ExecuteNonQueryAsync();
    }
    private static async Task<string> Scalar(NpgsqlConnection db, NpgsqlTransaction? tx, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, db, tx) { CommandTimeout = 30 };
        return Convert.ToString(await cmd.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)
            ?? throw new InvalidOperationException("Missing scalar fixture result.");
    }
    private static async Task<string> RowsDigest(NpgsqlConnection db, NpgsqlTransaction? tx = null)
        => await Scalar(db, tx, "SELECT md5(coalesce(jsonb_agg(to_jsonb(u) ORDER BY u.\"Id\")::text,'')) FROM public.\"Users\" u");

    private static async Task<string> FksDigest(NpgsqlConnection db, NpgsqlTransaction? tx = null)
        => await Scalar(db, tx, """
            SELECT md5(string_agg(n.nspname||'.'||t.relname||':'||c.conname||':'||pg_get_constraintdef(c.oid),
                '|' ORDER BY n.nspname,t.relname,c.conname))
            FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
            WHERE c.contype='f' AND (c.confrelid='public."Users"'::regclass OR c.conrelid='public."Users"'::regclass)
            """);
    private static async Task CheckTarget(NpgsqlConnection db)
    {
        Require(await Scalar(db,null, """
            SELECT (current_database()='tobe_identity_fixture' AND current_user='postgres'
                AND (SELECT count(*) FROM public."__EFMigrationsHistory")=56
                AND (SELECT count(*) FROM public."Users")=7
                AND NOT EXISTS (SELECT 1 FROM pg_class WHERE oid='public."Users"'::regclass
                  AND (relkind<>'r' OR relrowsecurity OR relforcerowsecurity)))::int
            """) == "1", "fixture target");
    }
    private static async Task CheckSchema(NpgsqlConnection db, bool applied)
    {
        Require(await Scalar(db,null, """
            SELECT count(*) FROM pg_index i JOIN pg_class ix ON ix.oid=i.indexrelid
            JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=i.indkey[0]
            WHERE i.indrelid='public."Users"'::regclass AND ix.relname='IX_Users_Email'
              AND i.indisunique AND i.indisvalid AND i.indisready AND i.indpred IS NULL
              AND i.indexprs IS NULL AND i.indnkeyatts=1 AND i.indnatts=1 AND a.attname='Email'
            """)=="1","email index preserved");
        Require(await Scalar(db,null, """
            SELECT count(*) FROM pg_index i JOIN pg_class ix ON ix.oid=i.indexrelid
            JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=i.indkey[0]
            WHERE i.indrelid='public."Users"'::regclass AND ix.relname='IX_Users_Phone'
              AND i.indisunique AND i.indisvalid AND i.indisready AND i.indexprs IS NULL
              AND i.indnkeyatts=1 AND i.indnatts=1 AND a.attname='Phone'
              AND pg_get_expr(i.indpred,i.indrelid)='("Phone" IS NOT NULL)'
            """)==(applied?"1":"0"),"phone index");
        Require(await Scalar(db,null, """
            SELECT count(*) FROM pg_constraint WHERE conrelid='public."Users"'::regclass AND contype='c' AND convalidated
              AND conname IN ('CK_Users_Email_CanonicalShape','CK_Users_Phone_E164Shape')
            """)==(applied?"2":"0"),"shape checks");
        if (!applied)
            Require(await Scalar(db,null, "SELECT (to_regclass('public.\"IX_Users_Phone\"') IS NULL)::int")=="1","no residual index");
    }

    private static async Task<bool> Apply(NpgsqlConnection db, bool expectRejection)
    {
        // READ COMMITTED deliberately: snapshot is taken after acquiring the lock,
        // never before a wait for a competing writer to finish.
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await Execute(db,tx,"SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='30s'; SET LOCAL idle_in_transaction_session_timeout='60s'; SET LOCAL search_path=pg_catalog");
        await Execute(db,tx,"LOCK TABLE public.\"Users\" IN ACCESS EXCLUSIVE MODE");
        IdentityDiscoveryReport report;
        await using (var cmd = new NpgsqlCommand("SELECT \"Email\",\"Phone\",\"IsActive\",\"IsDeleted\" FROM public.\"Users\"",db,tx))
        await using (var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess))
        {
            IEnumerable<IdentityInput> Stream()
            {
                while(reader.Read())
                    yield return new IdentityInput(reader.IsDBNull(0)?null:reader.GetString(0),
                        reader.IsDBNull(1)?null:reader.GetString(1),reader.GetBoolean(2),reader.GetBoolean(3));
            }
            report=IdentityDiscovery.Build(Stream(), maxRows:100);
        }
        bool blocked = report.Scanned!=7 || report.States.Any(s => s.Email.Invalid!=0 || s.Email.Changed!=0
                    || s.Phone.Invalid!=0 || s.Phone.Blank!=0 || s.Phone.Changed!=0)
            || report.CanonicalEmail.Groups!=0 || report.CanonicalPhone.Groups!=0
            || report.RawEmail.Groups!=0 || report.RawPhone.Groups!=0;
        if (blocked)
        {
            await tx.RollbackAsync();
            Require(expectRejection,"unexpected canonical conflict");
            Console.WriteLine("MIGRATION_GATE_REJECTED: invalid/noncanonical/conflicting identities");
            return false;
        }
        Require(!expectRejection,"dirty fixture unexpectedly admitted");
        await Execute(db,tx,await File.ReadAllTextAsync("migration-candidate/up.sql"));
        await tx.CommitAsync();
        return true;
    }

    public static async Task PrepareAsync(string connection)
    {
        await using var db = new NpgsqlConnection(connection); await db.OpenAsync();
        await CheckTarget(db); await CheckSchema(db,false);
        var original=await RowsDigest(db); var fks=await FksDigest(db);
        Require(!await Apply(db,true),"dirty fixture rejected");
        await CheckSchema(db,false);
        Require(original==await RowsDigest(db) && fks==await FksDigest(db),"rejected gate leaves data/schema intact");
        // Explicit synthetic fixture setup, NOT migration backfill or generic remediation.
        await using var tx=await db.BeginTransactionAsync();
        Require(await Execute(db,tx, """
            UPDATE public."Users" SET "Email"='inactive-fixture@example.invalid',"Phone"='+12025550124'
              WHERE "Email"=' AUDIT@example.invalid ' AND NOT "IsActive" AND NOT "IsDeleted";
            """)==1,"prepare inactive fixture");
        Require(await Execute(db,tx, """
            UPDATE public."Users" SET "Email"='deleted-fixture@example.invalid',"Phone"='+12025550125'
              WHERE "Email"='Audit@example.invalid' AND "IsDeleted";
            """)==1,"prepare deleted fixture");
        Require(await Execute(db,tx, """
            UPDATE public."Users" SET "Email"='blank-fixture@example.invalid',"Phone"=NULL
              WHERE "Email"='' AND NOT "IsActive" AND NOT "IsDeleted";
            """)==1,"prepare blank fixture");
        await tx.CommitAsync();
        Console.WriteLine("MIGRATION_CLEAN_SYNTHETIC_FIXTURE_READY");
    }

    private static async Task Reject(NpgsqlConnection db,string sql,string state,string constraint)
    {
        await using var tx=await db.BeginTransactionAsync();
        bool rejected=false;
        try { await Execute(db,tx,sql); }
        catch(PostgresException e) when (e.SqlState==state && e.ConstraintName==constraint) { rejected=true; }
        await tx.RollbackAsync();
        Require(rejected,"expected "+constraint);
        Console.WriteLine("CONSTRAINT_REJECTED: "+constraint);
    }

    private static async Task CheckConcurrency(string connection, NpgsqlConnection first)
    {
        // Two separate transactions contend for the same valid, previously unused phone.
        // Confirm the second statement is blocked before committing the first.
        await using var second=new NpgsqlConnection(connection); await second.OpenAsync();
        await using var tx1=await first.BeginTransactionAsync();
        await using var tx2=await second.BeginTransactionAsync();
        await Execute(first,tx1, """
            UPDATE public."Users" SET "Phone"='+12025550126' WHERE "Email"='other@example.invalid'
            """);
        var pid=second.ProcessID;
        var contender=Execute(second,tx2, """
            UPDATE public."Users" SET "Phone"='+12025550126' WHERE "Email"='nullphone@example.invalid'
            """);
        await using var observer=new NpgsqlConnection(connection); await observer.OpenAsync();
        bool waiting=false;
        for(int i=0;i<100 && !contender.IsCompleted;i++)
        {
            if(await Scalar(observer,null,$"SELECT (cardinality(pg_blocking_pids({pid}))>0)::int")=="1")
            { waiting=true; break; }
            await Task.Delay(50);
        }
        if(!waiting)
        {
            await tx1.RollbackAsync();
            try { await contender; } catch(PostgresException) { }
            await tx2.RollbackAsync();
            throw new InvalidOperationException("Concurrent uniqueness wait not observed.");
        }
        await tx1.CommitAsync();
        bool conflict=false;
        try { await contender; }
        catch(PostgresException e) when(e.SqlState=="23505" && e.ConstraintName=="IX_Users_Phone") { conflict=true; }
        await tx2.RollbackAsync();
        Require(conflict,"concurrent phone collision");
        // Restore only the known synthetic value for subsequent exact row comparison.
        Require(await Execute(first,null,"UPDATE public.\"Users\" SET \"Phone\"=NULL WHERE \"Email\"='other@example.invalid' AND \"Phone\"='+12025550126'")==1,"fixture reset");
        Console.WriteLine("CONCURRENT_PHONE_UNIQUENESS_COMPLETE: one committed, one named 23505");
    }

    public static async Task RehearseAsync(string connection)
    {
        await using var db=new NpgsqlConnection(connection); await db.OpenAsync();
        await CheckTarget(db); await CheckSchema(db,false);
        var rows=await RowsDigest(db); var fks=await FksDigest(db);
        Require(await Apply(db,false),"apply");
        await CheckSchema(db,true);
        Require(rows==await RowsDigest(db) && fks==await FksDigest(db),"apply preserves rows and FKs");
        Require(await Scalar(db,null,"SELECT count(*) FROM public.\"Users\" WHERE \"Phone\" IS NULL")=="4","multiple nulls");
        await Reject(db,"UPDATE public.\"Users\" SET \"Phone\"='+12025550125' WHERE \"Email\"='other@example.invalid'","23505","IX_Users_Phone");
        await Reject(db,"UPDATE public.\"Users\" SET \"Phone\"='+12025550124' WHERE \"Email\"='other@example.invalid'","23505","IX_Users_Phone");
        await Reject(db,"UPDATE public.\"Users\" SET \"Phone\"='09121234567' WHERE \"Email\"='other@example.invalid'","23514","CK_Users_Phone_E164Shape");
        await Reject(db,"UPDATE public.\"Users\" SET \"Email\"='UPPER@example.invalid' WHERE \"Email\"='other@example.invalid'","23514","CK_Users_Email_CanonicalShape");
        await Reject(db,"UPDATE public.\"Users\" SET \"Email\"='deleted-fixture@example.invalid' WHERE \"Email\"='other@example.invalid'","23505","IX_Users_Email");
        await CheckConcurrency(connection,db);
        Require(rows==await RowsDigest(db),"rejected operations preserve rows");
        await using(var tx=await db.BeginTransactionAsync())
        {
            await Execute(db,tx,"SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='30s'; SET LOCAL search_path=pg_catalog");
            await Execute(db,tx,"LOCK TABLE public.\"Users\" IN ACCESS EXCLUSIVE MODE");
            await Execute(db,tx,await File.ReadAllTextAsync("migration-candidate/down.sql"));
            await tx.CommitAsync();
        }
        await CheckSchema(db,false);
        Require(rows==await RowsDigest(db) && fks==await FksDigest(db),"rollback preserves rows and FKs");
        await Reject(db,"UPDATE public.\"Users\" SET \"Email\"='deleted-fixture@example.invalid' WHERE \"Email\"='other@example.invalid'","23505","IX_Users_Email");
        Require(await Apply(db,false),"reapply");
        await CheckSchema(db,true);
        Require(rows==await RowsDigest(db) && fks==await FksDigest(db),"reapply preserves rows and FKs");
        Console.WriteLine("MIGRATION_UP_DOWN_UP_COMPLETE");
    }
}
