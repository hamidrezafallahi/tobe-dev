using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClassTermId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "AcademicTerms"
                    ("Name", "Code", "StartDate", "EndDate", "Status", "CreatedAt", "IsDeleted", "IsActive")
                SELECT 'Legacy-Term', 'LEGACY', CURRENT_DATE - INTERVAL '1 month', CURRENT_DATE + INTERVAL '5 months',
                       'Open', NOW() AT TIME ZONE 'utc', FALSE, TRUE
                WHERE NOT EXISTS (
                    SELECT 1 FROM "AcademicTerms" WHERE "Code" = 'LEGACY'
                );
                """);

            migrationBuilder.AddColumn<int>(
                name: "TermId",
                table: "CourseClasses",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "CourseClasses" c
                SET "TermId" = t."Id"
                FROM "AcademicTerms" t
                WHERE c."TermId" IS NULL
                  AND t."Code" = 'LEGACY';
                """);

            migrationBuilder.AlterColumn<int>(
                name: "TermId",
                table: "CourseClasses",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseClasses_TermId",
                table: "CourseClasses",
                column: "TermId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourseClasses_AcademicTerms_TermId",
                table: "CourseClasses",
                column: "TermId",
                principalTable: "AcademicTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseClasses_AcademicTerms_TermId",
                table: "CourseClasses");

            migrationBuilder.DropIndex(
                name: "IX_CourseClasses_TermId",
                table: "CourseClasses");

            migrationBuilder.DropColumn(
                name: "TermId",
                table: "CourseClasses");
        }
    }
}
