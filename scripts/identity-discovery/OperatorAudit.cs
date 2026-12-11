using System.Data;
using System.Text.Json;
using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

internal static class OperatorAudit
{
    internal sealed record Report(DateTimeOffset CapturedAtUtc,int ServerVersionNumber,
        int MigrationCount,int IncomingForeignKeys,bool BaselineCatalogMatches,
        bool CanonicalValuesReady,IdentityDiscoveryReport Identity);
    private static void Require(bool ok) { if(!ok) throw new InvalidOperationException("Audit guard failed."); }

    // Only the explicit operator entry point accepts a local isolated copy.
    public static async Task RunOperatorAsync()
    {
        Require(Environment.GetEnvironmentVariable("TOBE_AUDIT_CONFIRM")=="ISOLATED_COPY_READ_ONLY");
        Require(int.TryParse(Environment.GetEnvironmentVariable("TOBE_AUDIT_PORT"),out int port)&&port is >0 and <=65535);
        var password=Environment.GetEnvironmentVariable("TOBE_AUDIT_PASSWORD");
        Require(!string.IsNullOrEmpty(password));
        var connection=new NpgsqlConnectionStringBuilder {
            Host="127.0.0.1",Port=port,Database="tobe_identity_audit_copy",Username="audit_reader",
            Password=password,SslMode=SslMode.Disable,Pooling=false,Timeout=5,CommandTimeout=30,IncludeErrorDetail=false
        }.ConnectionString;
        using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var report=await ReadAsync(connection,"tobe_identity_audit_copy",cts.Token);
        Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        Environment.ExitCode=report.BaselineCatalogMatches && report.CanonicalValuesReady ? 0 : 2;
    }

    internal static async Task<Report> ReadAsync(string connection,string expectedDatabase,CancellationToken ct)
    {
        var settings=new NpgsqlConnectionStringBuilder(connection);
        Require(settings.Host=="127.0.0.1" && settings.Database==expectedDatabase && settings.Username=="audit_reader");
        Require(expectedDatabase is "tobe_identity_audit_copy" or "tobe_identity_fixture");
        // Metadata only; do not invoke application initializer or EF migrations.
        await using var model=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        // This operator mode audits the pre-release baseline, not a migrated database.
        var expectedMigrations=model.Database.GetMigrations()
            .Where(m=>string.CompareOrdinal(m,"20261209072319_ContentLanguages")<=0).ToArray();
        Require(expectedMigrations.Length==56);
        var expectedFks=await File.ReadAllLinesAsync("expected-user-fks.txt",ct);
        Require(expectedFks.Length==35 && expectedFks.Distinct(StringComparer.Ordinal).Count()==35);

        await using var db=new NpgsqlConnection(connection); await db.OpenAsync(ct);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        NpgsqlCommand Command(string sql) => new(sql,db,tx){CommandTimeout=30};
        await using(var setup=Command("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='30s'; SET LOCAL lock_timeout='5s'; SET LOCAL idle_in_transaction_session_timeout='60s'; SET LOCAL search_path=pg_catalog; SET LOCAL TIME ZONE 'UTC'"))
            await setup.ExecuteNonQueryAsync(ct);
        await using(var guard=Command("""
            SELECT current_database()=@db AND session_user='audit_reader' AND current_user='audit_reader'
            AND current_setting('transaction_read_only')='on'
            AND NOT EXISTS (SELECT 1 FROM pg_roles r WHERE pg_has_role(current_user,r.oid,'MEMBER')
                AND (r.rolsuper OR r.rolbypassrls OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication
                     OR r.rolname IN ('pg_read_all_data','pg_write_all_data','pg_read_server_files','pg_write_server_files','pg_execute_server_program')))
            AND NOT has_schema_privilege('public','CREATE')
            AND (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
                WHERE n.nspname='public' AND c.relname IN ('Users','__EFMigrationsHistory')
                AND c.relkind='r' AND NOT c.relrowsecurity AND NOT c.relforcerowsecurity
                AND NOT has_table_privilege(c.oid,'INSERT,UPDATE,DELETE,TRUNCATE,TRIGGER,REFERENCES')
                AND NOT has_any_column_privilege(c.oid,'INSERT,UPDATE,REFERENCES'))=2
            AND NOT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
                WHERE n.nspname='public' AND c.relkind IN ('r','p','f') AND
                (has_table_privilege(c.oid,'INSERT,UPDATE,DELETE,TRUNCATE,TRIGGER')
                 OR has_any_column_privilege(c.oid,'INSERT,UPDATE')))
            AND (SELECT count(*) FROM pg_attribute WHERE attrelid='public."Users"'::regclass
                AND NOT attisdropped AND attnotnull AND atttypid='boolean'::regtype
                AND attname IN ('IsActive','IsDeleted'))=2
            """))
        {
            guard.Parameters.AddWithValue("db",expectedDatabase);
            Require(await guard.ExecuteScalarAsync(ct) is true);
        }
        int server;
        DateTimeOffset captured;
        await using(var cmd=Command("SELECT current_setting('server_version_num')::int,transaction_timestamp()"))
        await using(var r=await cmd.ExecuteReaderAsync(ct))
        {
            Require(await r.ReadAsync(ct));server=r.GetInt32(0);captured=r.GetFieldValue<DateTimeOffset>(1);
        }
        var migrations=new List<string>();
        await using(var cmd=Command("""SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId" COLLATE "C" LIMIT 1000"""))
        await using(var r=await cmd.ExecuteReaderAsync(ct))
            while(await r.ReadAsync(ct)) migrations.Add(r.GetString(0));
        var fks=new List<string>();bool fkShape=true;
        await using(var cmd=Command("""
            SELECT n.nspname,t.relname,a.attname,c.confdeltype::text,
                c.convalidated AND cardinality(c.conkey)=1 AND cardinality(c.confkey)=1
                AND c.confkey[1]=(SELECT attnum FROM pg_attribute WHERE attrelid=c.confrelid AND attname='Id')
            FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
            LEFT JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=c.conkey[1]
            WHERE c.contype='f' AND c.confrelid='public."Users"'::regclass
            LIMIT 1000
            """))
        await using(var r=await cmd.ExecuteReaderAsync(ct))
            while(await r.ReadAsync(ct))
            {
                if(r.GetString(0)!="public"||r.IsDBNull(2)||r.IsDBNull(4)||!r.GetBoolean(4)) fkShape=false;
                fks.Add(r.GetString(1)+"|"+(r.IsDBNull(2)?"":r.GetString(2))+"|"+r.GetString(3));
            }
        bool catalog;
        await using(var cmd=Command("""
            SELECT (SELECT count(*) FROM pg_attribute WHERE attrelid='public."Users"'::regclass AND NOT attisdropped AND
                ((attname='Email' AND attnotnull AND format_type(atttypid,atttypmod)='character varying(256)')
                OR (attname='Phone' AND NOT attnotnull AND format_type(atttypid,atttypmod)='character varying(30)')
                OR (attname='Id' AND attnotnull AND attidentity='d' AND atttypid='integer'::regtype)
                OR (attname='MustChangePassword' AND attnotnull AND atttypid='boolean'::regtype)))=4
            AND (SELECT count(*) FROM pg_index i JOIN pg_class ix ON ix.oid=i.indexrelid
                JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=i.indkey[0]
                WHERE i.indrelid='public."Users"'::regclass AND ix.relname='IX_Users_Email'
                AND i.indisunique AND i.indisvalid AND i.indisready AND i.indpred IS NULL
                AND i.indexprs IS NULL AND i.indnkeyatts=1 AND i.indnatts=1 AND a.attname='Email')=1
            AND NOT EXISTS (SELECT 1 FROM pg_index i JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=ANY(i.indkey)
                WHERE i.indrelid='public."Users"'::regclass AND a.attname='Phone')
            AND to_regclass('public."IdentityChangeRequests"') IS NULL
            AND to_regclass('public."VerifiedUserPhones"') IS NULL
            """))
            catalog=await cmd.ExecuteScalarAsync(ct) is true;
        catalog &= server>=160000 && server<170000 && fkShape
            && migrations.SequenceEqual(expectedMigrations)
            && fks.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(expectedFks.OrderBy(x=>x,StringComparer.Ordinal));
        IdentityDiscoveryReport report;
        await using(var cmd=Command("""SELECT "Email","Phone","IsActive","IsDeleted" FROM public."Users" """))
        await using(var r=await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess,ct))
        {
            IEnumerable<IdentityInput> Rows()
            {
                while(r.Read())
                {
                    ct.ThrowIfCancellationRequested();
                    yield return new IdentityInput(r.IsDBNull(0)?null:r.GetString(0),r.IsDBNull(1)?null:r.GetString(1),r.GetBoolean(2),r.GetBoolean(3));
                }
            }
            report=IdentityDiscovery.Build(Rows(),cancellationToken:ct);
        }
        await tx.RollbackAsync(ct);
        bool ready=report.States.All(s=>s.Email.Invalid==0 && s.Email.Changed==0 && s.Phone.Invalid==0
            && s.Phone.Blank==0 && s.Phone.Changed==0 && s.DeletedActiveFlag==0)
            && report.RawEmail.Groups==0 && report.RawPhone.Groups==0
            && report.CanonicalEmail.Groups==0 && report.CanonicalPhone.Groups==0;
        return new(captured,server,migrations.Count,fks.Count,catalog,ready,report);
    }
}
