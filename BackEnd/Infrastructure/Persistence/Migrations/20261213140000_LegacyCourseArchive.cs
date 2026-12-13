using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class LegacyCourseArchive : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("RelatedProgramId", "GrammarLessons", type: "integer", nullable: true);
        migrationBuilder.CreateIndex("IX_GrammarLessons_RelatedProgramId", "GrammarLessons", "RelatedProgramId");
        migrationBuilder.AddForeignKey("FK_GrammarLessons_Programs_RelatedProgramId", "GrammarLessons",
            "RelatedProgramId", "Programs", principalColumn: "Id", onDelete: ReferentialAction.Restrict);

        // Deliberately SQL-owned archive, outside the operational EF entity graph.
        // No FK to legacy rows: the archive must survive their later retirement.
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                CREATE TABLE public."LegacyCourseCutoverArchive" (
                    "SourceKind" varchar(40) NOT NULL,
                    "SourceId" integer NOT NULL,
                    "ReviewFingerprint" varchar(64) NOT NULL,
                    "Payload" jsonb NOT NULL,
                    "CapturedAt" timestamp with time zone NOT NULL DEFAULT now(),
                    PRIMARY KEY ("SourceKind", "SourceId"),
                    CHECK ("SourceId" > 0),
                    CHECK ("ReviewFingerprint" ~ '^[0-9a-f]{64}$')
                );
                """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $rollback_guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM public."LegacyCourseCutoverArchive")
                        OR EXISTS (SELECT 1 FROM public."GrammarLessons" WHERE "RelatedProgramId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Reviewed legacy migration data exists; use forward recovery or reviewed backup restoration';
                    END IF;
                END
                $rollback_guard$;
                DROP TABLE public."LegacyCourseCutoverArchive";
                """);
        migrationBuilder.DropForeignKey("FK_GrammarLessons_Programs_RelatedProgramId", "GrammarLessons");
        migrationBuilder.DropIndex("IX_GrammarLessons_RelatedProgramId", "GrammarLessons");
        migrationBuilder.DropColumn("RelatedProgramId", "GrammarLessons");
    }
}
