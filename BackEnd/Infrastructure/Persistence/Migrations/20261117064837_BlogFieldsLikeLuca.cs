using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BlogFieldsLikeLuca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Title",
                table: "Articles",
                newName: "TitleFa");

            migrationBuilder.RenameColumn(
                name: "Summary",
                table: "Articles",
                newName: "IntroFa");

            migrationBuilder.RenameColumn(
                name: "CoverImageUrl",
                table: "Articles",
                newName: "ThumbnailFile");

            migrationBuilder.RenameColumn(
                name: "ContentMd",
                table: "Articles",
                newName: "ContentFa");

            // Slugs shrink from 220 to 200 characters (luca-dev's Blogs.Slug).
            migrationBuilder.Sql(@"UPDATE ""Articles"" SET ""Slug"" = rtrim(left(""Slug"", 200), '-') WHERE length(""Slug"") > 200;");

            migrationBuilder.AlterColumn<string>(
                name: "Slug",
                table: "Articles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(220)",
                oldMaxLength: 220);

            migrationBuilder.AddColumn<int>(
                name: "AuthorId",
                table: "Articles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConclusionEn",
                table: "Articles",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConclusionFa",
                table: "Articles",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContentEn",
                table: "Articles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExcerptEn",
                table: "Articles",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExcerptFa",
                table: "Articles",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IntroEn",
                table: "Articles",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaDescriptionEn",
                table: "Articles",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaDescriptionFa",
                table: "Articles",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaKeywordsEn",
                table: "Articles",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaKeywordsFa",
                table: "Articles",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                table: "Articles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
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
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ArticleTags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    TagId = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_ArticleTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArticleTags_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticleTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Articles_AuthorId",
                table: "Articles",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleTags_ArticleId_TagId",
                table: "ArticleTags",
                columns: new[] { "ArticleId", "TagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArticleTags_IsDeleted",
                table: "ArticleTags",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleTags_TagId",
                table: "ArticleTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_IsDeleted",
                table: "Tags",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Slug",
                table: "Tags",
                column: "Slug",
                unique: true);

            // ----- carry the old data into the new columns / tables -----
            // Meta description: old limit 320, new 160.
            migrationBuilder.Sql(@"UPDATE ""Articles"" SET ""MetaDescriptionFa"" = left(btrim(""MetaDescription""), 160)
                WHERE ""MetaDescription"" IS NOT NULL AND btrim(""MetaDescription"") <> '';");

            // Free-text author name -> the staff/teacher user with that full name (if exactly one matches).
            migrationBuilder.Sql(@"UPDATE ""Articles"" a SET ""AuthorId"" = m.""Id""
                FROM (SELECT u.""FullName"", min(u.""Id"") AS ""Id"", count(*) AS n FROM ""Users"" u
                      WHERE u.""IsDeleted"" = false GROUP BY u.""FullName"") m
                WHERE a.""AuthorName"" IS NOT NULL AND m.n = 1 AND btrim(a.""AuthorName"") = m.""FullName"";");

            // Comma-separated tags -> Tags + ArticleTags rows, and the same list as Persian meta keywords.
            migrationBuilder.Sql(@"UPDATE ""Articles"" SET ""MetaKeywordsFa"" = left(""Tags"", 250)
                WHERE ""Tags"" IS NOT NULL AND btrim(""Tags"") <> '';");
            migrationBuilder.Sql(@"
                CREATE TEMP TABLE _article_tag_src AS
                SELECT a.""Id"" AS article_id,
                       left(regexp_replace(btrim(t.name), '\s+', ' ', 'g'), 100) AS name,
                       left(btrim(regexp_replace(regexp_replace(regexp_replace(regexp_replace(
                           replace(replace(replace(lower(btrim(t.name)), E'‌', '-'), 'ي', 'ی'), 'ك', 'ک'),
                           '[^a-z0-9؀-ۿ\s-]', '', 'g'),
                           '[ً-ٰٟۖ-ۭ]', '', 'g'),
                           '\s+', '-', 'g'), '-+', '-', 'g'), '-'), 120) AS slug
                FROM ""Articles"" a
                CROSS JOIN LATERAL regexp_split_to_table(a.""Tags"", '[,،]') AS t(name)
                WHERE a.""Tags"" IS NOT NULL AND btrim(t.name) <> '';
                DELETE FROM _article_tag_src WHERE slug = '';
                INSERT INTO ""Tags"" (""Name"", ""Slug"", ""CreatedAt"", ""IsDeleted"", ""IsActive"")
                SELECT DISTINCT ON (slug) name, slug, now() AT TIME ZONE 'utc', false, true
                FROM _article_tag_src ORDER BY slug, name
                ON CONFLICT (""Slug"") DO NOTHING;
                INSERT INTO ""ArticleTags"" (""ArticleId"", ""TagId"", ""CreatedAt"", ""IsDeleted"", ""IsActive"")
                SELECT DISTINCT s.article_id, t.""Id"", now() AT TIME ZONE 'utc', false, true
                FROM _article_tag_src s JOIN ""Tags"" t ON t.""Slug"" = s.slug
                ON CONFLICT (""ArticleId"", ""TagId"") DO NOTHING;
                DROP TABLE _article_tag_src;");

            migrationBuilder.DropColumn(
                name: "AuthorName",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "MetaDescription",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Articles");

            migrationBuilder.AddForeignKey(
                name: "FK_Articles_Users_AuthorId",
                table: "Articles",
                column: "AuthorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Articles_Users_AuthorId",
                table: "Articles");

            migrationBuilder.DropTable(
                name: "ArticleTags");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Articles_AuthorId",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "AuthorId",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ConclusionEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ConclusionFa",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ContentEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ExcerptEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "ExcerptFa",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "IntroEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "MetaDescriptionEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "MetaDescriptionFa",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "MetaKeywordsEn",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "MetaKeywordsFa",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "TitleEn",
                table: "Articles");

            migrationBuilder.RenameColumn(
                name: "TitleFa",
                table: "Articles",
                newName: "Title");

            migrationBuilder.RenameColumn(
                name: "ThumbnailFile",
                table: "Articles",
                newName: "CoverImageUrl");

            migrationBuilder.RenameColumn(
                name: "IntroFa",
                table: "Articles",
                newName: "Summary");

            migrationBuilder.RenameColumn(
                name: "ContentFa",
                table: "Articles",
                newName: "ContentMd");

            migrationBuilder.AlterColumn<string>(
                name: "Slug",
                table: "Articles",
                type: "character varying(220)",
                maxLength: 220,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<string>(
                name: "AuthorName",
                table: "Articles",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaDescription",
                table: "Articles",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "Articles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }
    }
}
