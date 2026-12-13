using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class UserLoginIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsForeignNational", table: "Users", type: "boolean", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Username", table: "Users", type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.CreateIndex(name: "IX_Users_Username", table: "Users", column: "Username", unique: true,
            filter: "\"IsDeleted\" = false AND \"Username\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Do not discard collected national IDs/usernames when rolling back.
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            migrationBuilder.Sql("""
                LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;
                DO $guard$ BEGIN
                    IF EXISTS (SELECT 1 FROM public."Users" WHERE "Username" IS NOT NULL OR "IsForeignNational" IS NOT NULL)
                    THEN RAISE EXCEPTION 'User login identity data exists; forward recovery required'; END IF;
                END $guard$;
                """);
        migrationBuilder.DropIndex(name: "IX_Users_Username", table: "Users");
        migrationBuilder.DropColumn(name: "Username", table: "Users");
        migrationBuilder.DropColumn(name: "IsForeignNational", table: "Users");
    }
}
