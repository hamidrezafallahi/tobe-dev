using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>Final physical Program/Class model used by the rollback-only verifier.
/// Not registered with the application host while legacy consumers remain.
/// The old context is retained solely for the legacy-compatible host and migration tooling.</summary>
public sealed class FinalProgramDbContext(DbContextOptions<FinalProgramDbContext> options)
    : AppDbContext(options)
{
    protected override bool FinalProgramModel => true;
}
