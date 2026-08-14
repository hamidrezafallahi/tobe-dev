using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClassModuleItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClassModuleItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModuleId = table.Column<int>(type: "integer", nullable: false),
                    ClassId = table.Column<int>(type: "integer", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LibraryItemId = table.Column<int>(type: "integer", nullable: true),
                    GrammarLessonId = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_ClassModuleItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassModuleItems_ClassModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "ClassModules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassModuleItems_CourseClasses_ClassId",
                        column: x => x.ClassId,
                        principalTable: "CourseClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassModuleItems_GrammarLessons_GrammarLessonId",
                        column: x => x.GrammarLessonId,
                        principalTable: "GrammarLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassModuleItems_LibraryItems_LibraryItemId",
                        column: x => x.LibraryItemId,
                        principalTable: "LibraryItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_ClassId",
                table: "ClassModuleItems",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_GrammarLessonId",
                table: "ClassModuleItems",
                column: "GrammarLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_IsDeleted",
                table: "ClassModuleItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_LibraryItemId",
                table: "ClassModuleItems",
                column: "LibraryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_ModuleId_GrammarLessonId",
                table: "ClassModuleItems",
                columns: new[] { "ModuleId", "GrammarLessonId" },
                unique: true,
                filter: "\"GrammarLessonId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_ModuleId_LibraryItemId",
                table: "ClassModuleItems",
                columns: new[] { "ModuleId", "LibraryItemId" },
                unique: true,
                filter: "\"LibraryItemId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClassModuleItems_ModuleId_SortOrder",
                table: "ClassModuleItems",
                columns: new[] { "ModuleId", "SortOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassModuleItems");
        }
    }
}
