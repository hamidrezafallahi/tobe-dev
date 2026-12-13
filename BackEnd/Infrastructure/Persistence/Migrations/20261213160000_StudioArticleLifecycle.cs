using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class StudioArticleLifecycle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IntegrationImportedSlug", "Articles", type: "character varying(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<int>("IntegrationReplacesArticleId", "Articles", type: "integer", nullable: true);
        migrationBuilder.AddColumn<int>("IntegrationSupersededByArticleId", "Articles", type: "integer", nullable: true);
        migrationBuilder.AddColumn<DateTime>("IntegrationUnpublishedAt", "Articles", type: "timestamp without time zone", nullable: true);
        migrationBuilder.AddColumn<int>("IntegrationUnpublishedBy", "Articles", type: "integer", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $guard$ BEGIN
                    IF EXISTS (SELECT 1 FROM "Articles" WHERE "IntegrationImportedSlug" IS NOT NULL
                        OR "IntegrationReplacesArticleId" IS NOT NULL OR "IntegrationSupersededByArticleId" IS NOT NULL
                        OR "IntegrationUnpublishedAt" IS NOT NULL OR "IntegrationUnpublishedBy" IS NOT NULL
                        OR "IntegrationDraftKey" LIKE 'revision-%') THEN
                        RAISE EXCEPTION 'Studio article lifecycle history exists; use forward recovery.';
                    END IF;
                END $guard$;
                """);
        migrationBuilder.DropColumn("IntegrationImportedSlug", "Articles");
        migrationBuilder.DropColumn("IntegrationReplacesArticleId", "Articles");
        migrationBuilder.DropColumn("IntegrationSupersededByArticleId", "Articles");
        migrationBuilder.DropColumn("IntegrationUnpublishedAt", "Articles");
        migrationBuilder.DropColumn("IntegrationUnpublishedBy", "Articles");
    }
}
