using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AssignmentSubmissionGrade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Feedback",
                table: "AssignmentSubmissions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GradedAt",
                table: "AssignmentSubmissions",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GradedByUserId",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Score",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_AssignmentId_Status",
                table: "AssignmentSubmissions",
                columns: new[] { "AssignmentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_GradedByUserId",
                table: "AssignmentSubmissions",
                column: "GradedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AssignmentSubmissions_Users_GradedByUserId",
                table: "AssignmentSubmissions",
                column: "GradedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AssignmentSubmissions_Users_GradedByUserId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_AssignmentId_Status",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_GradedByUserId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "Feedback",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "GradedAt",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "GradedByUserId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "Score",
                table: "AssignmentSubmissions");
        }
    }
}
