using LanguageInstitute.Application.Common.Identity;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LanguageInstitute.Infrastructure.Persistence;

public sealed class IdentityChangeStore(AppDbContext db, IConfiguration config) : IIdentityReservationStore
{
    public bool Enabled => config.GetValue<bool>("IdentityChange:Enabled");
    internal bool IsPostgres => db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL";

    // All calls must share the same context and Users lock transaction as the caller.
    internal NpgsqlCommand Command(string sql, params (string Name, object Value)[] parameters)
    {
        var tx = db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction
            ?? throw new InvalidOperationException("Identity reservation requires an active PostgreSQL transaction.");
        var cmd = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection(), tx) { CommandTimeout = 15 };
        foreach (var (name,value) in parameters) cmd.Parameters.AddWithValue(name,value);
        return cmd;
    }
    internal async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name,object Value)[] p)
    {
        await using var cmd=Command(sql,p);
        return await cmd.ExecuteNonQueryAsync(ct);
    }
    private async Task<int> SchemaCountAsync(CancellationToken ct)
    {
        if (!IsPostgres) return 0;
        await using var cmd=Command("""
            SELECT count(*)::int FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname='public' AND c.relkind='r' AND c.relname IN ('IdentityChangeRequests','VerifiedUserPhones')
            """);
        return (int)(await cmd.ExecuteScalarAsync(ct))!;
    }
    internal async Task<bool> ReadyAsync(CancellationToken ct) => Enabled && await SchemaCountAsync(ct)==2;
    public async Task<IdentityConflict> PendingConflictAsync(string? email,string? phone,CancellationToken ct)
    {
        int count=await SchemaCountAsync(ct);
        if(count==0 && !Enabled) return IdentityConflict.None;
        if(count!=2) return IdentityConflict.CapacityExceeded;
        await using var cmd=Command("""
            SELECT "Kind" FROM public."IdentityChangeRequests"
            WHERE "ExpiresAt">clock_timestamp()
            AND (("Kind"='email' AND "Value"=@email) OR ("Kind"='phone' AND "Value"=@phone))
            ORDER BY "Kind" LIMIT 1
            """,("email",email??""),("phone",phone??""));
        return (await cmd.ExecuteScalarAsync(ct)) switch {
            "email"=>IdentityConflict.Email,"phone"=>IdentityConflict.Phone,_=>IdentityConflict.None
        };
    }

    public async Task<int?> VerifiedPhoneOwnerAsync(string phone,CancellationToken ct)
    {
        if(!await ReadyAsync(ct)) return null;
        await using var cmd=Command("""
            SELECT v."UserId" FROM public."VerifiedUserPhones" v JOIN public."Users" u ON u."Id"=v."UserId"
            WHERE v."Phone"=@phone AND u."Phone"=v."Phone" AND u."IsActive" AND NOT u."IsDeleted"
            """,("phone",phone));
        return await cmd.ExecuteScalarAsync(ct) is int id ? id : null;
    }

    internal async Task<bool> HasPendingTargetAsync(int target,CancellationToken ct)
    {
        await using var cmd=Command("""SELECT EXISTS (SELECT 1 FROM public."IdentityChangeRequests" WHERE "TargetId"=@target)""",("target",target));
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    internal async Task<IdentityChangeTicket?> PendingAsync(int target,CancellationToken ct)
    {
        await using var cmd=Command("""
            SELECT "Id","ExpiresAt","Kind" FROM public."IdentityChangeRequests"
            WHERE "TargetId"=@target AND "Delivered" AND "Attempts">0 AND "ExpiresAt">clock_timestamp()
            """,("target",target));
        await using var r=await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new IdentityChangeTicket(r.GetGuid(0),r.GetFieldValue<DateTimeOffset>(1),r.GetString(2)) : null;
    }
    internal async Task<Challenge?> FindAsync(Guid id,int target,CancellationToken ct)
    {
        await using var cmd=Command("""
            SELECT "ActorId","Kind","Value","OldDigest","NewDigest","BaselineDigest","Attempts","Delivered"
            FROM public."IdentityChangeRequests" WHERE "Id"=@id AND "TargetId"=@target AND "ExpiresAt">clock_timestamp()
            """,("id",id),("target",target));
        await using var r=await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new Challenge(r.GetInt32(0),r.GetString(1),r.GetString(2),
            r.GetFieldValue<byte[]>(3),r.GetFieldValue<byte[]>(4),r.GetFieldValue<byte[]>(5),r.GetInt32(6),r.GetBoolean(7)) : null;
    }
    // No generated ToString with identity data.
    internal sealed class Challenge(int actorId,string kind,string value,byte[] oldDigest,byte[] newDigest,byte[] baseline,int attempts,bool delivered)
    {
        public int ActorId { get; }=actorId;
        public string Kind { get; }=kind;
        public string Value { get; }=value;
        public byte[] OldDigest { get; }=oldDigest;
        public byte[] NewDigest { get; }=newDigest;
        public byte[] Baseline { get; }=baseline;
        public int Attempts { get; }=attempts;
        public bool Delivered { get; }=delivered;
    }
}
