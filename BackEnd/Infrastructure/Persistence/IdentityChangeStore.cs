using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LanguageInstitute.Infrastructure.Persistence;

// SQL helper for lifecycle operations; historical identity tables are not used for authentication.
public sealed class IdentityChangeStore(AppDbContext db)
{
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
}
