using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

/// <summary>
/// Final academic schema migration identity. The reviewed migration tool performs
/// the data transfer, restrictive DDL, integrity checks and history insertion in
/// one transaction. Running a generic EF migration must never bypass that review.
/// </summary>
[DbContext(typeof(FinalProgramDbContext))]
[Migration(ProgramSchemaCompatibility.FinalMigrationId)]
public sealed class FinalProgramCutover : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException(
            "Final Program cutover requires the explicit reviewed migration tool; automatic EF migration is not authorized.");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException(
            "Final Program cutover is irreversible through EF; use reviewed backup recovery.");
}
