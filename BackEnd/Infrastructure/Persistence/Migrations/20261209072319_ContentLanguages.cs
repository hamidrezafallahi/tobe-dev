using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContentLanguages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VocabularyWords_NormalizedWord",
                table: "VocabularyWords");

            migrationBuilder.DropIndex(
                name: "IX_StudentWords_UserId_NormalizedWord",
                table: "StudentWords");

            migrationBuilder.AddColumn<int>(
                name: "LanguageId",
                table: "VocabularyWords",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "LanguageId",
                table: "StudentWords",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "LanguageId",
                table: "SessionVocabularyItems",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "LanguageId",
                table: "GrammarLessons",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "ContentLanguages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'2', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentLanguages", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "ContentLanguages",
                columns: new[] { "Id", "Name", "NormalizedName" },
                values: new object[] { 1, "English", "ENGLISH" });

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyWords_LanguageId_NormalizedWord",
                table: "VocabularyWords",
                columns: new[] { "LanguageId", "NormalizedWord" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_LanguageId",
                table: "StudentWords",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_UserId_LanguageId_NormalizedWord",
                table: "StudentWords",
                columns: new[] { "UserId", "LanguageId", "NormalizedWord" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SessionVocabularyItems_LanguageId",
                table: "SessionVocabularyItems",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarLessons_LanguageId",
                table: "GrammarLessons",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentLanguages_NormalizedName",
                table: "ContentLanguages",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_GrammarLessons_ContentLanguages_LanguageId",
                table: "GrammarLessons",
                column: "LanguageId",
                principalTable: "ContentLanguages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SessionVocabularyItems_ContentLanguages_LanguageId",
                table: "SessionVocabularyItems",
                column: "LanguageId",
                principalTable: "ContentLanguages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentWords_ContentLanguages_LanguageId",
                table: "StudentWords",
                column: "LanguageId",
                principalTable: "ContentLanguages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VocabularyWords_ContentLanguages_LanguageId",
                table: "VocabularyWords",
                column: "LanguageId",
                principalTable: "ContentLanguages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GrammarLessons_ContentLanguages_LanguageId",
                table: "GrammarLessons");

            migrationBuilder.DropForeignKey(
                name: "FK_SessionVocabularyItems_ContentLanguages_LanguageId",
                table: "SessionVocabularyItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentWords_ContentLanguages_LanguageId",
                table: "StudentWords");

            migrationBuilder.DropForeignKey(
                name: "FK_VocabularyWords_ContentLanguages_LanguageId",
                table: "VocabularyWords");

            migrationBuilder.DropTable(
                name: "ContentLanguages");

            migrationBuilder.DropIndex(
                name: "IX_VocabularyWords_LanguageId_NormalizedWord",
                table: "VocabularyWords");

            migrationBuilder.DropIndex(
                name: "IX_StudentWords_LanguageId",
                table: "StudentWords");

            migrationBuilder.DropIndex(
                name: "IX_StudentWords_UserId_LanguageId_NormalizedWord",
                table: "StudentWords");

            migrationBuilder.DropIndex(
                name: "IX_SessionVocabularyItems_LanguageId",
                table: "SessionVocabularyItems");

            migrationBuilder.DropIndex(
                name: "IX_GrammarLessons_LanguageId",
                table: "GrammarLessons");

            migrationBuilder.DropColumn(
                name: "LanguageId",
                table: "VocabularyWords");

            migrationBuilder.DropColumn(
                name: "LanguageId",
                table: "StudentWords");

            migrationBuilder.DropColumn(
                name: "LanguageId",
                table: "SessionVocabularyItems");

            migrationBuilder.DropColumn(
                name: "LanguageId",
                table: "GrammarLessons");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyWords_NormalizedWord",
                table: "VocabularyWords",
                column: "NormalizedWord",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_UserId_NormalizedWord",
                table: "StudentWords",
                columns: new[] { "UserId", "NormalizedWord" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }
    }
}
