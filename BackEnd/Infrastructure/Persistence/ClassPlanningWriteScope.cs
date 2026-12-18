using System.Data;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>
/// A database-wide transaction advisory lock, shared by all scheduling writers across API instances.
/// A single lock also protects teacher conflicts between different classes. SQLite takes a writer
/// reservation at transaction start. No application-instance-only lock or schema change.
/// </summary>
public sealed class ClassPlanningWriteScope(AppDbContext db) : IClassPlanningWriteScope
{
    public async Task<IClassPlanningTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Nested class planning transaction is not supported.");
        var provider = db.Database.ProviderName;
        var postgres = provider == "Npgsql.EntityFrameworkCore.PostgreSQL";
        var sqlite = provider == "Microsoft.EntityFrameworkCore.Sqlite";
        if (!postgres && !sqlite)
            throw new InvalidOperationException("Unsupported class planning database provider.");

        var tx = await db.Database.BeginTransactionAsync(
            postgres ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (postgres)
            {
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='10s'", cancellationToken);
                await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(20261212, 2003)", cancellationToken);
            }
            return new Transaction(tx, db);
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }

    private sealed class Transaction(IDbContextTransaction tx, AppDbContext db) : IClassPlanningTransaction
    {
        private bool disposed;
        private bool committed;
        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            await tx.CommitAsync(cancellationToken);
            committed = true;
        }
        public async ValueTask DisposeAsync()
        {
            if (disposed) return;
            disposed = true;
            await tx.DisposeAsync();
            if (!committed) db.ChangeTracker.Clear();
        }
    }
}
