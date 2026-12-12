using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class ClassOwnedSyllabus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("SyllabusSummary", "CourseClasses",
            type: "character varying(2000)", maxLength: 2000, nullable: true);
        migrationBuilder.Sql("""
            UPDATE "CourseClasses" AS cls
            SET "SyllabusSummary" = c."SyllabusSummary"
            FROM "Courses" AS c
            WHERE cls."CourseId" = c."Id";
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $rollback_guard$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM "CourseClasses" cls
                        LEFT JOIN "Courses" c ON c."Id" = cls."CourseId"
                        WHERE cls."SyllabusSummary" IS DISTINCT FROM c."SyllabusSummary"
                    ) THEN
                        RAISE EXCEPTION 'Class-specific syllabus exists; use forward recovery or reviewed backup restoration';
                    END IF;
                END
                $rollback_guard$;
                """);

        migrationBuilder.DropColumn("SyllabusSummary", "CourseClasses");
    }
}
