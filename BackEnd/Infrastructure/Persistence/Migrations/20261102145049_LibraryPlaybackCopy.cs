using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LibraryPlaybackCopy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PlaybackMimeType",
                table: "LibraryItems",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaybackPath",
                table: "LibraryItems",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlaybackStatus",
                table: "LibraryItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_LibraryItems_PlaybackStatus_MediaType",
                table: "LibraryItems",
                columns: new[] { "PlaybackStatus", "MediaType" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LibraryItems_PlaybackStatus_MediaType",
                table: "LibraryItems");

            migrationBuilder.DropColumn(
                name: "PlaybackMimeType",
                table: "LibraryItems");

            migrationBuilder.DropColumn(
                name: "PlaybackPath",
                table: "LibraryItems");

            migrationBuilder.DropColumn(
                name: "PlaybackStatus",
                table: "LibraryItems");
        }
    }
}
