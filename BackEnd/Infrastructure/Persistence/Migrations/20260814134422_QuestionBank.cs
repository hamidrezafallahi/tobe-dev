using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuestionBank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BankItemId",
                table: "QuizQuestions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QuestionBankItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Prompt = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LevelCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_QuestionBankItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuestionBankItems_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuestionBankChoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BankItemId = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    IsCorrect = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_QuestionBankChoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuestionBankChoices_QuestionBankItems_BankItemId",
                        column: x => x.BankItemId,
                        principalTable: "QuestionBankItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_BankItemId",
                table: "QuizQuestions",
                column: "BankItemId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_QuizId_BankItemId",
                table: "QuizQuestions",
                columns: new[] { "QuizId", "BankItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankChoices_BankItemId_SortOrder",
                table: "QuestionBankChoices",
                columns: new[] { "BankItemId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankChoices_IsDeleted",
                table: "QuestionBankChoices",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankItems_CreatedByUserId",
                table: "QuestionBankItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankItems_IsDeleted",
                table: "QuestionBankItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankItems_LevelCode",
                table: "QuestionBankItems",
                column: "LevelCode");

            migrationBuilder.AddForeignKey(
                name: "FK_QuizQuestions_QuestionBankItems_BankItemId",
                table: "QuizQuestions",
                column: "BankItemId",
                principalTable: "QuestionBankItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuizQuestions_QuestionBankItems_BankItemId",
                table: "QuizQuestions");

            migrationBuilder.DropTable(
                name: "QuestionBankChoices");

            migrationBuilder.DropTable(
                name: "QuestionBankItems");

            migrationBuilder.DropIndex(
                name: "IX_QuizQuestions_BankItemId",
                table: "QuizQuestions");

            migrationBuilder.DropIndex(
                name: "IX_QuizQuestions_QuizId_BankItemId",
                table: "QuizQuestions");

            migrationBuilder.DropColumn(
                name: "BankItemId",
                table: "QuizQuestions");
        }
    }
}
