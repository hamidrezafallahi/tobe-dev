using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class ProgramPublicCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("PublicAudience", "Programs", type: "character varying(1000)", maxLength: 1000, nullable: true);
        migrationBuilder.AddColumn<string>("PublicDescription", "Programs", type: "character varying(8000)", maxLength: 8000, nullable: true);
        migrationBuilder.AddColumn<string>("PublicHighlights", "Programs", type: "character varying(2000)", maxLength: 2000, nullable: true);
        migrationBuilder.AddColumn<string>("PublicImageUrl", "Programs", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<string>("PublicLanguage", "Programs", type: "character varying(60)", maxLength: 60, nullable: true);
        migrationBuilder.AddColumn<string>("PublicShortDescription", "Programs", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<bool>("PublicIsPublished", "Programs", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<int>("PublicSortOrder", "Programs", type: "integer", nullable: false, defaultValue: 0);
        // Existing course profiles remain unchanged. No automatic publication or content merge.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $rollback_guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Programs" WHERE "PublicIsPublished" OR "PublicSortOrder" <> 0
                        OR "PublicAudience" IS NOT NULL OR "PublicDescription" IS NOT NULL OR "PublicHighlights" IS NOT NULL OR "PublicImageUrl" IS NOT NULL OR "PublicLanguage" IS NOT NULL OR "PublicShortDescription" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Program public profile data exists; use forward recovery or reviewed backup restoration';
                    END IF;
                END
                $rollback_guard$;
                """);
        migrationBuilder.DropColumn("PublicAudience", "Programs");
        migrationBuilder.DropColumn("PublicDescription", "Programs");
        migrationBuilder.DropColumn("PublicHighlights", "Programs");
        migrationBuilder.DropColumn("PublicImageUrl", "Programs");
        migrationBuilder.DropColumn("PublicLanguage", "Programs");
        migrationBuilder.DropColumn("PublicShortDescription", "Programs");
        migrationBuilder.DropColumn("PublicIsPublished", "Programs");
        migrationBuilder.DropColumn("PublicSortOrder", "Programs");
    }
}
