using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClassroomLearningRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IntroVideoUrl",
                table: "TeacherProfiles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequestedClassId",
                table: "PlacementRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AgendaStepStartedAt",
                table: "LiveSessions",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentAgendaIndex",
                table: "LiveSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Topic",
                table: "LiveSessions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TalkSeconds",
                table: "LiveSessionParticipants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "LibraryItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Level",
                table: "LibraryItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RelatedCourseId",
                table: "GrammarLessons",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GrammarPracticeQuestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GrammarLessonId = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Prompt = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Options = table.Column<string>(type: "character varying(605)", maxLength: 605, nullable: false),
                    CorrectIndex = table.Column<int>(type: "integer", nullable: false),
                    Explanation = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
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
                    table.PrimaryKey("PK_GrammarPracticeQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrammarPracticeQuestions_GrammarLessons_GrammarLessonId",
                        column: x => x.GrammarLessonId,
                        principalTable: "GrammarLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LiveSessionAgendaItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LiveSessionId = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Minutes = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_LiveSessionAgendaItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LiveSessionAgendaItems_LiveSessions_LiveSessionId",
                        column: x => x.LiveSessionId,
                        principalTable: "LiveSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModuleItemCompletions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModuleItemId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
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
                    table.PrimaryKey("PK_ModuleItemCompletions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModuleItemCompletions_ClassModuleItems_ModuleItemId",
                        column: x => x.ModuleItemId,
                        principalTable: "ClassModuleItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ModuleItemCompletions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionFeedbacks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LiveSessionId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Tags = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_SessionFeedbacks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionFeedbacks_LiveSessions_LiveSessionId",
                        column: x => x.LiveSessionId,
                        principalTable: "LiveSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionFeedbacks_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SessionVocabularyItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LiveSessionId = table.Column<int>(type: "integer", nullable: false),
                    ClassId = table.Column<int>(type: "integer", nullable: false),
                    Word = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Ipa = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    PartOfSpeech = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Meaning = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Example = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_SessionVocabularyItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionVocabularyItems_LiveSessions_LiveSessionId",
                        column: x => x.LiveSessionId,
                        principalTable: "LiveSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentWords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Word = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NormalizedWord = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Ipa = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Meaning = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Example = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SourceSessionId = table.Column<int>(type: "integer", nullable: true),
                    SourceVocabularyItemId = table.Column<int>(type: "integer", nullable: true),
                    Box = table.Column<int>(type: "integer", nullable: false),
                    DueAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ReviewCount = table.Column<int>(type: "integer", nullable: false),
                    LastReviewedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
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
                    table.PrimaryKey("PK_StudentWords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentWords_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlacementRequests_RequestedClassId",
                table: "PlacementRequests",
                column: "RequestedClassId");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarLessons_RelatedCourseId",
                table: "GrammarLessons",
                column: "RelatedCourseId");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPracticeQuestions_GrammarLessonId_SortOrder",
                table: "GrammarPracticeQuestions",
                columns: new[] { "GrammarLessonId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPracticeQuestions_IsDeleted",
                table: "GrammarPracticeQuestions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_LiveSessionAgendaItems_IsDeleted",
                table: "LiveSessionAgendaItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_LiveSessionAgendaItems_LiveSessionId_SortOrder",
                table: "LiveSessionAgendaItems",
                columns: new[] { "LiveSessionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleItemCompletions_IsDeleted",
                table: "ModuleItemCompletions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_ModuleItemCompletions_ModuleItemId_UserId",
                table: "ModuleItemCompletions",
                columns: new[] { "ModuleItemId", "UserId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ModuleItemCompletions_UserId",
                table: "ModuleItemCompletions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFeedbacks_IsDeleted",
                table: "SessionFeedbacks",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFeedbacks_LiveSessionId_UserId",
                table: "SessionFeedbacks",
                columns: new[] { "LiveSessionId", "UserId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFeedbacks_UserId",
                table: "SessionFeedbacks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionVocabularyItems_ClassId",
                table: "SessionVocabularyItems",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionVocabularyItems_IsDeleted",
                table: "SessionVocabularyItems",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SessionVocabularyItems_LiveSessionId",
                table: "SessionVocabularyItems",
                column: "LiveSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_IsDeleted",
                table: "StudentWords",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_UserId_DueAt",
                table: "StudentWords",
                columns: new[] { "UserId", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentWords_UserId_NormalizedWord",
                table: "StudentWords",
                columns: new[] { "UserId", "NormalizedWord" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_GrammarLessons_Courses_RelatedCourseId",
                table: "GrammarLessons",
                column: "RelatedCourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PlacementRequests_CourseClasses_RequestedClassId",
                table: "PlacementRequests",
                column: "RequestedClassId",
                principalTable: "CourseClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GrammarLessons_Courses_RelatedCourseId",
                table: "GrammarLessons");

            migrationBuilder.DropForeignKey(
                name: "FK_PlacementRequests_CourseClasses_RequestedClassId",
                table: "PlacementRequests");

            migrationBuilder.DropTable(
                name: "GrammarPracticeQuestions");

            migrationBuilder.DropTable(
                name: "LiveSessionAgendaItems");

            migrationBuilder.DropTable(
                name: "ModuleItemCompletions");

            migrationBuilder.DropTable(
                name: "SessionFeedbacks");

            migrationBuilder.DropTable(
                name: "SessionVocabularyItems");

            migrationBuilder.DropTable(
                name: "StudentWords");

            migrationBuilder.DropIndex(
                name: "IX_PlacementRequests_RequestedClassId",
                table: "PlacementRequests");

            migrationBuilder.DropIndex(
                name: "IX_GrammarLessons_RelatedCourseId",
                table: "GrammarLessons");

            migrationBuilder.DropColumn(
                name: "IntroVideoUrl",
                table: "TeacherProfiles");

            migrationBuilder.DropColumn(
                name: "RequestedClassId",
                table: "PlacementRequests");

            migrationBuilder.DropColumn(
                name: "AgendaStepStartedAt",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "CurrentAgendaIndex",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "Topic",
                table: "LiveSessions");

            migrationBuilder.DropColumn(
                name: "TalkSeconds",
                table: "LiveSessionParticipants");

            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "LibraryItems");

            migrationBuilder.DropColumn(
                name: "Level",
                table: "LibraryItems");

            migrationBuilder.DropColumn(
                name: "RelatedCourseId",
                table: "GrammarLessons");
        }
    }
}
