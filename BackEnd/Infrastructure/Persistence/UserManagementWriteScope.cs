using System.Data;
using LanguageInstitute.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LanguageInstitute.Infrastructure.Persistence;

// PostgreSQL table lock serializes management mutations and excludes competing Users DML
// until commit. Deliberately coarse for this phase; revisit throughput before release.
public sealed class UserManagementWriteScope(AppDbContext db) : IUserManagementWriteScope
{
    public async Task<IUserManagementTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Nested user management transaction is not supported.");
        var provider = db.Database.ProviderName;
        bool postgres = provider == "Npgsql.EntityFrameworkCore.PostgreSQL";
        bool sqlite = provider == "Microsoft.EntityFrameworkCore.Sqlite";
        if (!postgres && !sqlite)
            throw new InvalidOperationException("Unsupported user management database provider.");
        // SQLite's non-deferred serializable transaction takes the writer reservation at begin.
        var tx = await db.Database.BeginTransactionAsync(
            postgres ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (postgres)
            {
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='5s'", cancellationToken);
                await db.Database.ExecuteSqlRawAsync("LOCK TABLE public.\"Users\" IN SHARE ROW EXCLUSIVE MODE", cancellationToken);
            }
            return new Transaction(tx);
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }

    private sealed class Transaction(IDbContextTransaction tx) : IUserManagementTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => tx.CommitAsync(cancellationToken);
        private bool disposed;
        public async ValueTask DisposeAsync()
        {
            if (disposed) return;
            disposed = true;
            await tx.DisposeAsync();
        }
    }
}
