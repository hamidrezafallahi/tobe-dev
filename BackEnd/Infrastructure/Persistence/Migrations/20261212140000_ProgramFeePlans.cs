using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class ProgramFeePlans : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("ProgramId", "FeePlans", type: "integer", nullable: true);
        migrationBuilder.AddForeignKey("FK_FeePlans_Programs_ProgramId", "FeePlans", "ProgramId",
            "Programs", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_FeePlans_ProgramScope", "FeePlans",
            "\"ProgramId\" IS NULL OR (\"ProgramId\" > 0 AND \"CourseId\" IS NULL AND \"ClassId\" IS NULL)");
        migrationBuilder.CreateIndex("IX_FeePlans_ProgramId", "FeePlans", "ProgramId", unique: true,
            filter: "\"ProgramId\" IS NOT NULL AND \"TermId\" IS NULL AND \"IsDeleted\" = false");
        migrationBuilder.CreateIndex("IX_FeePlans_ProgramId_TermId", "FeePlans", new[] { "ProgramId", "TermId" },
            unique: true, filter: "\"ProgramId\" IS NOT NULL AND \"TermId\" IS NOT NULL AND \"IsDeleted\" = false");
        // No automatic tariff merge or update of historical invoices.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $rollback_guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "FeePlans" WHERE "ProgramId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Program fee plans exist; use forward recovery or reviewed backup restoration';
                    END IF;
                END
                $rollback_guard$;
                """);

        migrationBuilder.DropForeignKey("FK_FeePlans_Programs_ProgramId", "FeePlans");
        migrationBuilder.DropCheckConstraint("CK_FeePlans_ProgramScope", "FeePlans");
        migrationBuilder.DropIndex("IX_FeePlans_ProgramId", "FeePlans");
        migrationBuilder.DropIndex("IX_FeePlans_ProgramId_TermId", "FeePlans");
        migrationBuilder.DropColumn("ProgramId", "FeePlans");
    }
}
