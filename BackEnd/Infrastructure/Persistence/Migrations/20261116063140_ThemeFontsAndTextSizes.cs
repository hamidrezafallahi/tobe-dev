using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ThemeFontsAndTextSizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BodyTextSize",
                table: "ThemeSettings",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<int>(
                name: "BodyTextSizePx",
                table: "ThemeSettings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FontFamily",
                table: "ThemeSettings",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "vazirmatn");

            migrationBuilder.AddColumn<string>(
                name: "HeadingFontFamily",
                table: "ThemeSettings",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "vazirmatn");

            migrationBuilder.AddColumn<string>(
                name: "HeadingTextSize",
                table: "ThemeSettings",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<int>(
                name: "HeadingTextSizePx",
                table: "ThemeSettings",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomFonts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NameFa = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FileUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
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
                    table.PrimaryKey("PK_CustomFonts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFonts_IsActive",
                table: "CustomFonts",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFonts_IsDeleted",
                table: "CustomFonts",
                column: "IsDeleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomFonts");

            migrationBuilder.DropColumn(
                name: "BodyTextSize",
                table: "ThemeSettings");

            migrationBuilder.DropColumn(
                name: "BodyTextSizePx",
                table: "ThemeSettings");

            migrationBuilder.DropColumn(
                name: "FontFamily",
                table: "ThemeSettings");

            migrationBuilder.DropColumn(
                name: "HeadingFontFamily",
                table: "ThemeSettings");

            migrationBuilder.DropColumn(
                name: "HeadingTextSize",
                table: "ThemeSettings");

            migrationBuilder.DropColumn(
                name: "HeadingTextSizePx",
                table: "ThemeSettings");
        }
    }
}
