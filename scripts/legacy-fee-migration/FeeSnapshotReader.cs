using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Tobe.LegacyFees;

public static class FeeSnapshotReader
{
    // Caller owns the transaction. CLI uses PostgreSQL REPEATABLE READ READ ONLY;
    // synthetic rehearsal uses a rollback-only transaction.
    public static async Task<FeeSnapshot> ReadAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A consistent database transaction is required.");
        var programs = await db.AcademicPrograms.IgnoreQueryFilters().AsNoTracking()
            .Select(x => new ProgramRow(x.Id, x.IsDeleted)).ToArrayAsync(ct);
        var terms = await db.AcademicTerms.IgnoreQueryFilters().AsNoTracking()
            .Select(x => new TermRow(x.Id, x.IsDeleted)).ToArrayAsync(ct);
        var courses = await db.Courses.IgnoreQueryFilters().AsNoTracking()
            .Select(x => new CourseRow(x.Id, x.ProgramId, x.Name, x.IsDeleted)).ToArrayAsync(ct);
        var classes = await db.CourseClasses.IgnoreQueryFilters().AsNoTracking()
            .Select(x => new ClassRow(x.Id, x.CourseId, x.ProgramId, x.TermId, x.Title, x.IsDeleted)).ToArrayAsync(ct);
        var tariffs = await db.FeePlans.IgnoreQueryFilters().AsNoTracking()
            .Select(x => new TariffRow(x.Id, x.CourseId, x.ProgramId, x.ClassId, x.TermId, x.Title, x.Amount,
                x.Currency, x.IsDeleted, x.IsActive)).ToArrayAsync(ct);
        var references = await db.InvoiceLineItems.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.FeePlanId.HasValue).GroupBy(x => x.FeePlanId)
            .Select(g => new FeeReference(g.Key!.Value, g.Count())).ToArrayAsync(ct);
        return new(programs, terms, courses, classes, tariffs, references);
    }
}
