using System.Data;
using LanguageInstitute.Application.Capabilities.StudioArticles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>One database transaction and advisory lock for all managed article writers, across instances.</summary>
public sealed class StudioArticleWriteScope(AppDbContext db) : IStudioArticleWriteScope
{
    public async Task<IStudioArticleTransaction> BeginAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction != null) throw new InvalidOperationException("Nested article write transaction.");
        var postgres = db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL";
        if (!postgres && db.Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
            throw new InvalidOperationException("Unsupported article write provider.");
        var tx = await db.Database.BeginTransactionAsync(postgres ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable, ct);
        try
        {
            if (postgres)
            {
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='10s'", ct);
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(20261213, 7007)", ct);
            }
            return new Transaction(db, tx);
        }
        catch { await tx.DisposeAsync(); throw; }
    }
    private sealed class Transaction(AppDbContext db, IDbContextTransaction tx) : IStudioArticleTransaction
    {
        private bool committed;
        public async Task CommitAsync(CancellationToken ct)
        {
            await tx.CommitAsync(ct);
            committed = true;
        }
        public async ValueTask DisposeAsync()
        {
            await tx.DisposeAsync();
            if (!committed) db.ChangeTracker.Clear();
        }
    }
}
