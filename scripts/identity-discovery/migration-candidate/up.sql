-- STAGED REHEARSAL ONLY. Not an EF Migration; do not execute in an existing database.
-- The harness holds ACCESS EXCLUSIVE before the canonical scan and throughout DDL.
DO $fixture_guard$
BEGIN
 IF current_database() <> 'tobe_identity_fixture' OR current_user <> 'postgres'
    OR NOT EXISTS (SELECT 1 FROM pg_catalog.pg_locks
      WHERE pid=pg_backend_pid() AND locktype='relation' AND relation='public."Users"'::regclass
        AND mode='AccessExclusiveLock' AND granted)
 THEN RAISE EXCEPTION 'identity migration fixture guard failed'; END IF;
END
$fixture_guard$;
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
