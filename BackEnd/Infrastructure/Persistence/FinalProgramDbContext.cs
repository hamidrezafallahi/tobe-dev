using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>Final physical Program/Class model used by the rollback-only verifier.
/// Not registered with the application host while legacy consumers remain.
/// The old context is retained solely for the legacy-compatible host and migration tooling.</summary>
public sealed class FinalProgramDbContext(DbContextOptions<FinalProgramDbContext> options)
    : AppDbContext(options)
{
    protected override bool FinalProgramModel => true;

    private void RejectRetiredWrites()
    {
        foreach (var e in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            switch (e.Entity)
            {
                case CourseClass c when c.CourseId.HasValue || c.Course is not null ||
                    c.ProgramId is not > 0 || c.PlannedSessionCount is not > 0 ||
                    c.SessionDurationMinutes is not (>= 15 and <= 240):
                    throw new DomainException("Final classes require a Program and explicit session plan, without Course links.");
                case GrammarLesson g when g.RelatedCourseId.HasValue || g.RelatedCourse is not null:
                    throw new DomainException("Final grammar links may reference Programs only.");
                case FeePlan f when f.ArchivedCourseId.HasValue || f.CourseId.HasValue || f.Course is not null:
                    throw new DomainException("Historical fee plans are immutable.");
                case GradebookWeightPolicy g when g.ArchivedCourseId.HasValue || g.CourseId.HasValue || g.Course is not null:
                    throw new DomainException("Historical grade weights are immutable.");
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectRetiredWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RejectRetiredWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
