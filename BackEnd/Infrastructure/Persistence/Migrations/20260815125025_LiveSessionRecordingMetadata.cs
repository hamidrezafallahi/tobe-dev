using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LiveSessionRecordingMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RecordingEndedAt",
                table: "LiveSessions",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecordingFailureReason",
                table: "LiveSessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecordingPath",
                table: "LiveSessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecordingStartedAt",
                table: "LiveSessions",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecordingStatus",
                table: "LiveSessions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordingEndedAt",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "RecordingFailureReason",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "RecordingPath",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "RecordingStartedAt",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "RecordingStatus",
                table: "LiveSessions");
        }
    }
}
