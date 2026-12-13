using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LanguageInstitute.Infrastructure.Persistence.Migrations.McpIdentity;

// SQL-only infrastructure ledger, deliberately outside the educational EF model and OpenIddict entities.
[DbContext(typeof(McpIdentityDbContext))]
[Migration("20261213110000_ConsentDecisionReplay")]
public sealed class ConsentDecisionReplay : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "McpConsentDecisions" (
                "Fingerprint" varchar(64) PRIMARY KEY,
                "ExpiresAtUnixMs" bigint NOT NULL
            );
            CREATE INDEX "IX_McpConsentDecisions_ExpiresAtUnixMs"
                ON "McpConsentDecisions" ("ExpiresAtUnixMs");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""DROP TABLE "McpConsentDecisions";""");
}
