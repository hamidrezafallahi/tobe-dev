using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations.Application
{
    /// <inheritdoc />
    public partial class IndexNowSubmissionHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastAttemptAtUtc",
                table: "IndexNowOutbox",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastHttpStatus",
                table: "IndexNowOutbox",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedUrlsJson",
                table: "IndexNowOutbox",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IndexNowOutbox_CreatedAtUtc_Id",
                table: "IndexNowOutbox",
                columns: new[] { "CreatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IndexNowOutbox_CreatedAtUtc_Id",
                table: "IndexNowOutbox");

            migrationBuilder.DropColumn(
                name: "LastAttemptAtUtc",
                table: "IndexNowOutbox");

            migrationBuilder.DropColumn(
                name: "LastHttpStatus",
                table: "IndexNowOutbox");

            migrationBuilder.DropColumn(
                name: "SubmittedUrlsJson",
                table: "IndexNowOutbox");
        }
    }
}
