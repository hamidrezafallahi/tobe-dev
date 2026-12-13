using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class SharedUserContacts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""SET LOCAL lock_timeout='5s'; LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;""");
        migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
        migrationBuilder.DropIndex(name: "IX_Users_Phone", table: "Users");
        migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true,
            filter: "\"IsDeleted\" = false");
        migrationBuilder.CreateIndex(name: "IX_Users_Phone", table: "Users", column: "Phone",
            filter: "\"IsDeleted\" = false AND \"Phone\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                SET LOCAL lock_timeout='5s';
                LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;
                DO $guard$ BEGIN
                    IF EXISTS (SELECT 1 FROM public."Users" GROUP BY "Email" HAVING count(*) > 1)
                       OR EXISTS (SELECT 1 FROM public."Users" WHERE "Phone" IS NOT NULL GROUP BY "Phone" HAVING count(*) > 1)
                    THEN RAISE EXCEPTION 'Shared contact data exists; forward recovery required'; END IF;
                END $guard$;
                """);
        migrationBuilder.DropIndex(name: "IX_Users_Phone", table: "Users");
        migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
        migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true);
        migrationBuilder.CreateIndex(name: "IX_Users_Phone", table: "Users", column: "Phone", unique: true,
            filter: "\"Phone\" IS NOT NULL");
    }
}
