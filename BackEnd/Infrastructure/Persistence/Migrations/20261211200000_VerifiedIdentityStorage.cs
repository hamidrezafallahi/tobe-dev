using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations;

/// <summary>
/// PostgreSQL-only identity storage owned explicitly by SQL migrations, not mapped EF entities.
/// The previous EF model/snapshot remains unchanged. No data backfill or verification.
/// </summary>
public partial class VerifiedIdentityStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new System.NotSupportedException("Verified identity storage requires PostgreSQL.");

        migrationBuilder.Sql("""
            SET LOCAL lock_timeout='5s';
            LOCK TABLE public."Users" IN ACCESS EXCLUSIVE MODE;
            -- Shape guards only. The shared .NET normalizer remains authoritative.
            ALTER TABLE public."Users"
             ADD CONSTRAINT "CK_Users_Email_CanonicalShape" CHECK
             ("Email" COLLATE "C" = lower("Email" COLLATE "C")
              AND "Email" COLLATE "C" ~ '^[!-~]+$'
              AND "Email" COLLATE "C" ~ '^[^@]+@[^@]+$'),
             ADD CONSTRAINT "CK_Users_Phone_E164Shape" CHECK
             ("Phone" IS NULL OR "Phone" COLLATE "C" ~ '^[+][1-9][0-9]{1,14}$');
            CREATE UNIQUE INDEX "IX_Users_Phone" ON public."Users" ("Phone")
             WHERE "Phone" IS NOT NULL;
            -- Existing IX_Users_Email, primary keys and all relationships remain intact.
            CREATE TABLE public."IdentityChangeRequests" (
                "Id" uuid PRIMARY KEY,
                "TargetId" integer NOT NULL REFERENCES public."Users" ("Id") ON DELETE RESTRICT,
                "ActorId" integer NOT NULL REFERENCES public."Users" ("Id") ON DELETE RESTRICT,
                "Kind" varchar(5) NOT NULL CHECK ("Kind" IN ('email','phone')),
                "Value" varchar(256) NOT NULL,
                "OldDigest" bytea NOT NULL CHECK (octet_length("OldDigest")=32),
                "NewDigest" bytea NOT NULL CHECK (octet_length("NewDigest")=32),
                "BaselineDigest" bytea NOT NULL CHECK (octet_length("BaselineDigest")=32),
                "ExpiresAt" timestamptz NOT NULL,
                "Attempts" integer NOT NULL CHECK ("Attempts" BETWEEN 0 AND 5),
                "Delivered" boolean NOT NULL DEFAULT false,
                UNIQUE ("TargetId"),
                UNIQUE ("Kind","Value")
            );
            CREATE TABLE public."VerifiedUserPhones" (
                "UserId" integer PRIMARY KEY REFERENCES public."Users" ("Id") ON DELETE RESTRICT,
                "Phone" varchar(16) NOT NULL UNIQUE CHECK ("Phone" ~ '^[+][1-9][0-9]{1,14}$'),
                "VerifiedAt" timestamptz NOT NULL
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new System.NotSupportedException("Verified identity storage requires PostgreSQL.");

        migrationBuilder.Sql("""
            SET LOCAL lock_timeout='5s';
            LOCK TABLE public."Users", public."IdentityChangeRequests", public."VerifiedUserPhones" IN ACCESS EXCLUSIVE MODE;
            DO $rollback_guard$
            BEGIN
                IF EXISTS (SELECT 1 FROM public."IdentityChangeRequests")
                   OR EXISTS (SELECT 1 FROM public."VerifiedUserPhones")
                THEN RAISE EXCEPTION 'Identity storage contains data; forward recovery required'; END IF;
            END
            $rollback_guard$;
            DROP TABLE public."IdentityChangeRequests";
            DROP TABLE public."VerifiedUserPhones";
            DROP INDEX public."IX_Users_Phone";
            ALTER TABLE public."Users"
                DROP CONSTRAINT "CK_Users_Email_CanonicalShape",
                DROP CONSTRAINT "CK_Users_Phone_E164Shape";
            """);
    }
}
