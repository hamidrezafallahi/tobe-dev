-- Only for disposable tobe_identity_fixture, never run on an existing application database.
\set ON_ERROR_STOP on
DO $$ BEGIN
 IF current_database() <> 'tobe_identity_fixture' OR EXISTS (SELECT 1 FROM public."Users")
 THEN RAISE EXCEPTION 'fixture guard failed'; END IF;
END $$;
INSERT INTO public."Roles" ("Name","CreatedAt","IsActive","IsDeleted") VALUES
 ('Student', now() AT TIME ZONE 'UTC', true, false), ('Guest', now() AT TIME ZONE 'UTC', true, false);
INSERT INTO public."Users" ("Email","PasswordHash","FullName","Phone","RoleId","CreatedAt","IsActive","IsDeleted")
SELECT v.email,'synthetic-not-a-password-hash','Synthetic fixture',v.phone,r."Id",now() AT TIME ZONE 'UTC',v.active,v.deleted
FROM (VALUES
 ('audit@example.invalid','+12025550123','Student',true,false),
 (' AUDIT@example.invalid ','+12025550123','Student',false,false),
 ('Audit@example.invalid','0012025550123','Student',true,true),
 ('guest-fixture@guest.invalid',NULL,'Guest',true,false),
 ('',' ','Student',false,false),
 ('nullphone@example.invalid',NULL,'Student',false,true),
 ('other@example.invalid',NULL,'Student',true,false)
) AS v(email,phone,role,active,deleted)
JOIN public."Roles" r ON r."Name"=v.role;
CREATE ROLE audit_reader LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS PASSWORD :'reader_password';
GRANT CONNECT ON DATABASE tobe_identity_fixture TO audit_reader;
GRANT USAGE ON SCHEMA public TO audit_reader;
GRANT SELECT ("Id","Email","Phone","RoleId","IsActive","IsDeleted","MustChangePassword") ON public."Users" TO audit_reader;
GRANT SELECT ON public."__EFMigrationsHistory" TO audit_reader;
