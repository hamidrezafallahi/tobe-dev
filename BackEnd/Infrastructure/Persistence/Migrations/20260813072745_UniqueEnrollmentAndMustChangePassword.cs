using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueEnrollmentAndMustChangePassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClassEnrollments_ClassId_StudentUserId",
                table: "ClassEnrollments");

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_ClassId_StudentUserId",
                table: "ClassEnrollments",
                columns: new[] { "ClassId", "StudentUserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClassEnrollments_ClassId_StudentUserId",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "Users");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_ClassId_StudentUserId",
                table: "ClassEnrollments",
                columns: new[] { "ClassId", "StudentUserId" });
        }
    }
}
