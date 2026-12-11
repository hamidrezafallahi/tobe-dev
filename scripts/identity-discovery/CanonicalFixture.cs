using System.Data;
using System.Text.Json;
using LanguageInstitute.Application.Common.Identity;
using Npgsql;

internal static class CanonicalFixture
{
    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Canonical fixture assertion failed: " + name);
    }

    public static void CheckContract()
    {
        int count = 0;
        void Email(string? input, IdentityValueState state, string? expected = null)
        {
            var result = IdentityNormalizer.Email(input);
            Require(result.State == state && result.Canonical == expected, "email-" + ++count);
        }
        void Phone(string? input, IdentityValueState state, string? expected = null)
        {
            var result = IdentityNormalizer.Phone(input);
            Require(result.State == state && result.Canonical == expected, "phone-" + ++count);
        }
        const IdentityValueState valid = IdentityValueState.Valid, missing = IdentityValueState.Missing, invalid = IdentityValueState.Invalid;
        Email(" A.B+tag@EXAMPLE.INVALID ", valid, "a.b+tag@example.invalid");
        Email("guest-fixture@guest.invalid", valid, "guest-fixture@guest.invalid");
        Email("director@institute.local", valid, "director@institute.local");
        Email(null, missing); Email(" \t", missing); Email("a..b@example.invalid", invalid);
        Email("Name <a@example.invalid>", invalid); Email("a@-example.invalid", invalid);
        Email("a@example", invalid); Email("a@éxample.invalid", invalid);
        Email(new string('a',65)+"@example.invalid", invalid);
        Email(new string('a', 513), invalid);
        Phone("09121234567", valid, "+989121234567");
        Phone("+98 912 123 4567", valid, "+989121234567");
        Phone("00989121234567", valid, "+989121234567");
        Phone("۰۹۱۲۱۲۳۴۵۶۷", valid, "+989121234567");
        Phone("٠٩١٢١٢٣٤٥٦٧", valid, "+989121234567");
        Phone("+1 (202) 555-0123", valid, "+12025550123");
        Phone("0012025550123", valid, "+12025550123");
        Phone("09121234568", valid, "+989121234568");
        Phone(null, missing); Phone("   ", missing); Phone("9121234567", invalid);
        Phone("+9809121234567", invalid); Phone("989121234567", invalid);
        Phone("09121234567 ext 1", invalid); Phone("0912abc4567", invalid);
        Phone("0912", invalid); Phone("+0000000000", invalid); Phone("0912(1234567", invalid);
        Phone("0912\u200f1234567", invalid); Phone(new string('1',129), invalid);
        var empty = IdentityDiscovery.Build(Array.Empty<IdentityInput>());
        Require(empty.Scanned == 0 && empty.States.All(s => s.Total == 0), "empty"); count++;
        var rows = new[] { new IdentityInput(" A@EXAMPLE.INVALID ", "09121234567", true, false),
            new IdentityInput("a@example.invalid", "۰۰۹۸۹۱۲۱۲۳۴۵۶۷", false, false),
            new IdentityInput("a@example.invalid", "+989121234567", true, true),
            new IdentityInput("a+tag@example.invalid", null, true, false),
            new IdentityInput("invalid", "invalid", false, false),
            new IdentityInput("invalid", "invalid", false, true) };
        var r = IdentityDiscovery.Build(rows);
        Require(r.Scanned == 6 && r.States.All(x=>x.Total==2) && r.States[2].DeletedActiveFlag==1, "states"); count++;
        Require(r.CanonicalEmail == new CollisionCounts(1,3,1,1,1,1) && r.CanonicalPhone == new CollisionCounts(1,3,1,1,1,1), "canonical collision"); count++;
        Require(r.RawEmail.Groups==2 && r.RawPhone.Groups==1 && r.RawPhone.AffectedRows==2, "raw invalid exact collisions"); count++;
        Require(r.States[1].Email.Invalid==1 && r.States[2].Phone.Invalid==1, "invalid excluded"); count++;
        var json=JsonSerializer.Serialize(r);
        Require(!json.Contains("@example", StringComparison.OrdinalIgnoreCase) && !json.Contains("989121234567"), "no PII"); count++;
        bool capacity=false;
        try { IdentityDiscovery.Build(rows, 1); } catch (InvalidOperationException) { capacity=true; }
        Require(capacity,"capacity"); count++;
        using var cts = new CancellationTokenSource(); cts.Cancel();
        bool cancelled=false;
        try { IdentityDiscovery.Build(rows, cancellationToken:cts.Token); } catch(OperationCanceledException) { cancelled=true; }
        Require(cancelled,"cancellation"); count++;
        Console.WriteLine($"CANONICAL_CONTRACT_COMPLETE: {count} assertions");
    }

    public static async Task CheckDatabaseAsync(string connection)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await using (var setup = new NpgsqlCommand("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='30s'; SET LOCAL lock_timeout='5s'; SET LOCAL search_path=pg_catalog",db,tx))
            await setup.ExecuteNonQueryAsync();
        await using (var guard = new NpgsqlCommand("SELECT current_database()='tobe_identity_fixture' AND current_user='audit_reader' AND current_setting('transaction_read_only')='on' AND NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname=current_user AND (rolsuper OR rolbypassrls)) AND EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relname='Users' AND c.relkind='r' AND NOT c.relrowsecurity AND NOT c.relforcerowsecurity AND NOT has_table_privilege(c.oid,'INSERT,UPDATE,DELETE,TRUNCATE,TRIGGER') AND NOT has_any_column_privilege(c.oid,'INSERT,UPDATE'))",db,tx))
            Require(await guard.ExecuteScalarAsync() is true,"database guard");
        await using var command = new NpgsqlCommand("SELECT \"Email\",\"Phone\",\"IsActive\",\"IsDeleted\" FROM public.\"Users\"", db, tx);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess);
        IEnumerable<IdentityInput> Stream()
        {
            while(reader.Read())
                yield return new IdentityInput(reader.IsDBNull(0)?null:reader.GetString(0),
                    reader.IsDBNull(1)?null:reader.GetString(1),reader.GetBoolean(2),reader.GetBoolean(3));
        }
        var result=IdentityDiscovery.Build(Stream(), maxRows:100);
        await reader.DisposeAsync();
        Require(result.Scanned==7 && result.States.Select(s=>s.Total).SequenceEqual(new[]{3,2,2}),"PG states");
        Require(result.States[2].DeletedActiveFlag==1 && result.States[1].Email.Invalid==1 && result.States[1].Phone.Blank==1,"PG invalid/blank");
        Require(result.CanonicalEmail==new CollisionCounts(1,3,1,1,1,1),"PG email collision");
        Require(result.CanonicalPhone==new CollisionCounts(1,3,1,1,1,1),"PG phone collision");
        Require(result.RawEmail.Groups==0 && result.RawPhone==new CollisionCounts(1,2,0,1,1,0),"PG raw collisions");
        await tx.RollbackAsync();
        Console.WriteLine("CANONICAL_POSTGRES_FIXTURE_COMPLETE: 7 rows; aggregate-only assertions passed");
        var operatorReport=await OperatorAudit.ReadAsync(connection,"tobe_identity_fixture",CancellationToken.None);
        Require(operatorReport.BaselineCatalogMatches && !operatorReport.CanonicalValuesReady
            && operatorReport.Identity.Scanned==7 && operatorReport.Identity.CanonicalEmail.Groups==1
            && operatorReport.Identity.CanonicalPhone.Groups==1,"operator aggregate and catalog parity");
        Console.WriteLine("T08_OPERATOR_AUDIT_FIXTURE_COMPLETE: dirty baseline correctly blocked");
    }
}
