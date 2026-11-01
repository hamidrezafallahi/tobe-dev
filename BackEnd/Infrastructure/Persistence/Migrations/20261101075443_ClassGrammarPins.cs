using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClassGrammarPins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Words already in the list were added by staff or the seed file and stay on the public page.
            migrationBuilder.AddColumn<bool>(
                name: "IsPublished",
                table: "VocabularyWords",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "PartOfSpeech",
                table: "VocabularyWords",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SessionGrammarItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LiveSessionId = table.Column<int>(type: "integer", nullable: false),
                    ClassId = table.Column<int>(type: "integer", nullable: false),
                    GrammarLessonId = table.Column<int>(type: "integer", nullable: false),
                    PinnedByUserId = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_SessionGrammarItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionGrammarItems_GrammarLessons_GrammarLessonId",
                        column: x => x.GrammarLessonId,
                        principalTable: "GrammarLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionGrammarItems_LiveSessions_LiveSessionId",
                        column: x => x.LiveSessionId,
                        principalTable: "LiveSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentGrammarLessons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    GrammarLessonId = table.Column<int>(type: "integer", nullable: false),
                    SourceSessionId = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_StudentGrammarLessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentGrammarLessons_GrammarLessons_GrammarLessonId",
                        column: x => x.GrammarLessonId,
                        principalTable: "GrammarLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentGrammarLessons_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SessionGrammarItems_ClassId",
                table: "SessionGrammarItems",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionGrammarItems_GrammarLessonId",
                table: "SessionGrammarItems",
                column: "GrammarLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionGrammarItems_IsDeleted",
                table: "SessionGrammarItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SessionGrammarItems_LiveSessionId",
                table: "SessionGrammarItems",
                column: "LiveSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGrammarLessons_GrammarLessonId",
                table: "StudentGrammarLessons",
                column: "GrammarLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGrammarLessons_IsDeleted",
                table: "StudentGrammarLessons",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGrammarLessons_UserId_GrammarLessonId",
                table: "StudentGrammarLessons",
                columns: new[] { "UserId", "GrammarLessonId" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SessionGrammarItems");

            migrationBuilder.DropTable(
                name: "StudentGrammarLessons");

            migrationBuilder.DropColumn(
                name: "IsPublished",
                table: "VocabularyWords");

            migrationBuilder.DropColumn(
                name: "PartOfSpeech",
                table: "VocabularyWords");
        }
    }
}
