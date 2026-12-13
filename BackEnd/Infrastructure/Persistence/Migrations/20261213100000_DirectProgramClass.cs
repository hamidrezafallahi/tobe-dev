using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class DirectProgramClass : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("ProgramId", "CourseClasses", type: "integer", nullable: true);
        migrationBuilder.AddColumn<int>("PlannedSessionCount", "CourseClasses", type: "integer", nullable: true);
        migrationBuilder.AddColumn<int>("SessionDurationMinutes", "CourseClasses", type: "integer", nullable: true);

        // Copy the nominal legacy plan without touching existing sessions, invoices or enrollments.
        // Free classes remain unassigned until reviewed by staff.
        migrationBuilder.Sql("""
            UPDATE "CourseClasses" AS cls
            SET "ProgramId" = c."ProgramId",
                "PlannedSessionCount" = c."DefaultSessionCount",
                "SessionDurationMinutes" = c."DefaultDurationMinutes"
            FROM "Courses" AS c
            WHERE cls."CourseId" = c."Id";
            """);

        migrationBuilder.CreateIndex("IX_CourseClasses_ProgramId", "CourseClasses", "ProgramId");
        migrationBuilder.AddForeignKey("FK_CourseClasses_Programs_ProgramId", "CourseClasses", "ProgramId",
            "Programs", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Do not silently discard a new direct assignment or independently edited class plan.
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $rollback_guard$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM "CourseClasses" cls
                        LEFT JOIN "Courses" c ON c."Id" = cls."CourseId"
                        WHERE cls."ProgramId" IS DISTINCT FROM c."ProgramId"
                           OR cls."PlannedSessionCount" IS DISTINCT FROM c."DefaultSessionCount"
                           OR cls."SessionDurationMinutes" IS DISTINCT FROM c."DefaultDurationMinutes"
                    ) THEN
                        RAISE EXCEPTION 'Class-specific program or plan data exists; use forward recovery or reviewed backup restoration';
                    END IF;
                END
                $rollback_guard$;
                """);

        migrationBuilder.DropForeignKey("FK_CourseClasses_Programs_ProgramId", "CourseClasses");
        migrationBuilder.DropIndex("IX_CourseClasses_ProgramId", "CourseClasses");
        migrationBuilder.DropColumn("ProgramId", "CourseClasses");
        migrationBuilder.DropColumn("PlannedSessionCount", "CourseClasses");
        migrationBuilder.DropColumn("SessionDurationMinutes", "CourseClasses");
    }
}
