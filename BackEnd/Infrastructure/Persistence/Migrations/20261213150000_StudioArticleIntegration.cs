using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class StudioArticleIntegration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IntegrationClient", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationDraftKey", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationContentId", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationIntentId", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationContentHash", "Articles", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationRequestHash", "Articles", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationSnapshotHash", "Articles", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationPublishKey", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationApprovalId", "Articles", type: "character varying(128)", maxLength: 128, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationPublishHash", "Articles", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>("IntegrationPublicUrl", "Articles", type: "character varying(2048)", maxLength: 2048, nullable: true);
        migrationBuilder.AddColumn<int>("IntegrationRevision", "Articles", type: "integer", nullable: true);
        migrationBuilder.AddColumn<long>("IntegrationDraftVersion", "Articles", type: "bigint", nullable: true);
        migrationBuilder.CreateIndex("IX_Articles_IntegrationClient_IntegrationDraftKey", "Articles", new[] { "IntegrationClient", "IntegrationDraftKey" }, unique: true);
        migrationBuilder.CreateIndex("IX_Articles_IntegrationClient_IntegrationPublishKey", "Articles", new[] { "IntegrationClient", "IntegrationPublishKey" }, unique: true);
        migrationBuilder.CreateIndex("IX_Articles_IntegrationClient_IntegrationApprovalId", "Articles", new[] { "IntegrationClient", "IntegrationApprovalId" }, unique: true);
        migrationBuilder.CreateIndex("IX_Articles_IntegrationClient_IntegrationContentId_Integration~", "Articles", new[] { "IntegrationClient", "IntegrationContentId", "IntegrationRevision" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                DO $guard$ BEGIN
                    IF EXISTS (SELECT 1 FROM "Articles" WHERE "IntegrationClient" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Studio article receipts exist; use forward recovery.';
                    END IF;
                END $guard$;
                """);
        migrationBuilder.DropIndex("IX_Articles_IntegrationClient_IntegrationDraftKey", "Articles");
        migrationBuilder.DropIndex("IX_Articles_IntegrationClient_IntegrationPublishKey", "Articles");
        migrationBuilder.DropIndex("IX_Articles_IntegrationClient_IntegrationApprovalId", "Articles");
        migrationBuilder.DropIndex("IX_Articles_IntegrationClient_IntegrationContentId_Integration~", "Articles");
        migrationBuilder.DropColumn("IntegrationClient", "Articles");
        migrationBuilder.DropColumn("IntegrationDraftKey", "Articles");
        migrationBuilder.DropColumn("IntegrationContentId", "Articles");
        migrationBuilder.DropColumn("IntegrationIntentId", "Articles");
        migrationBuilder.DropColumn("IntegrationContentHash", "Articles");
        migrationBuilder.DropColumn("IntegrationRequestHash", "Articles");
        migrationBuilder.DropColumn("IntegrationSnapshotHash", "Articles");
        migrationBuilder.DropColumn("IntegrationPublishKey", "Articles");
        migrationBuilder.DropColumn("IntegrationApprovalId", "Articles");
        migrationBuilder.DropColumn("IntegrationPublishHash", "Articles");
        migrationBuilder.DropColumn("IntegrationPublicUrl", "Articles");
        migrationBuilder.DropColumn("IntegrationRevision", "Articles");
        migrationBuilder.DropColumn("IntegrationDraftVersion", "Articles");
    }
}
