-- STAGED ONLY: not registered in EF Core. Reviewed deployment and T02 operational gate required.
-- Install transactionally only after all writers are coordinated. No backfill or verified flags.
BEGIN;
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
COMMIT;
