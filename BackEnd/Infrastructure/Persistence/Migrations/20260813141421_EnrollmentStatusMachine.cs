using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnrollmentStatusMachine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActivatedAt",
                table: "ClassEnrollments",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DroppedAt",
                table: "ClassEnrollments",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EnrolledAt",
                table: "ClassEnrollments",
                type: "timestamp without time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "ClassEnrollments",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ClassEnrollments",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.Sql("""
                UPDATE "ClassEnrollments"
                SET "Status" = 'Active',
                    "EnrolledAt" = "CreatedAt",
                    "ActivatedAt" = COALESCE("ActivatedAt", "CreatedAt")
                WHERE "Status" = '' OR "Status" = 'Active' OR "EnrolledAt" = TIMESTAMP '0001-01-01';
                """);

            migrationBuilder.CreateTable(
                name: "EnrollmentStatusChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EnrollmentId = table.Column<int>(type: "integer", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<int>(type: "integer", nullable: true),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: true),
                    DeletedBy = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnrollmentStatusChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnrollmentStatusChanges_ClassEnrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalTable: "ClassEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO "EnrollmentStatusChanges"
                    ("EnrollmentId", "FromStatus", "ToStatus", "Note", "ChangedAt",
                     "CreatedAt", "IsDeleted", "IsActive", "CreatedBy")
                SELECT e."Id", NULL, 'Active', 'Legacy enrollment backfilled as Active', e."EnrolledAt",
                       e."EnrolledAt", FALSE, TRUE, e."CreatedBy"
                FROM "ClassEnrollments" e
                WHERE NOT EXISTS (
                    SELECT 1 FROM "EnrollmentStatusChanges" c WHERE c."EnrollmentId" = e."Id"
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_Status",
                table: "ClassEnrollments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_EnrollmentStatusChanges_EnrollmentId",
                table: "EnrollmentStatusChanges",
                column: "EnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EnrollmentStatusChanges_IsDeleted",
                table: "EnrollmentStatusChanges",
                column: "IsDeleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnrollmentStatusChanges");

            migrationBuilder.DropIndex(
                name: "IX_ClassEnrollments_Status",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "ActivatedAt",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "DroppedAt",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "EnrolledAt",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ClassEnrollments");
        }
    }
}
