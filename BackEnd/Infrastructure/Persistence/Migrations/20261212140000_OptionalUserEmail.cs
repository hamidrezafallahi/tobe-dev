using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

public partial class OptionalUserEmail : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new System.NotSupportedException("Optional email requires PostgreSQL.");
        migrationBuilder.Sql("""
            SET LOCAL lock_timeout='5s';
            LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;
            """);
        migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
        migrationBuilder.AlterColumn<string>(name: "Email", table: "Users", type: "character varying(256)",
            maxLength: 256, nullable: true, oldClrType: typeof(string), oldType: "character varying(256)", oldMaxLength: 256);
        migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true,
            filter: "\"IsDeleted\" = false AND \"Email\" IS NOT NULL");
        // Preserve the existing canonical-email check: NULL passes the SQL CHECK.
        // Old accounts keep their existing email; an email-less account needs its own login identity.
        migrationBuilder.Sql("""
            ALTER TABLE public."Users" ADD CONSTRAINT "CK_Users_LoginIdentityPresent"
            CHECK ("Email" IS NOT NULL OR ("Username" IS NOT NULL AND length("Username") > 0 AND "IsForeignNational" IS NOT NULL));
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET LOCAL lock_timeout='5s';
            LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;
            DO $guard$ BEGIN
                IF EXISTS (SELECT 1 FROM public."Users" WHERE "Email" IS NULL)
                THEN RAISE EXCEPTION 'Email-less accounts exist; forward recovery required'; END IF;
            END $guard$;
            ALTER TABLE public."Users" DROP CONSTRAINT "CK_Users_LoginIdentityPresent";
            """);
        migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
        migrationBuilder.AlterColumn<string>(name: "Email", table: "Users", type: "character varying(256)",
            maxLength: 256, nullable: false, oldClrType: typeof(string), oldType: "character varying(256)", oldMaxLength: 256, oldNullable: true);
        migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true,
            filter: "\"IsDeleted\" = false");
    }
}
