using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LiveSessionPublicLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PublicJoinToken",
                table: "LiveSessions",
                type: "character varying(22)",
                maxLength: 22,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ViaPublicLink",
                table: "LiveSessionParticipants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_LiveSessions_PublicJoinToken",
                table: "LiveSessions",
                column: "PublicJoinToken",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LiveSessions_PublicJoinToken",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "PublicJoinToken",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "ViaPublicLink",
                table: "LiveSessionParticipants");
        }
    }
}
