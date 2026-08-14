using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AssignmentSubmissionWritingRubric : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RubricContent",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RubricLanguage",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RubricOrganization",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RubricContent",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "RubricLanguage",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "RubricOrganization",
                table: "AssignmentSubmissions");
        }
    }
}
