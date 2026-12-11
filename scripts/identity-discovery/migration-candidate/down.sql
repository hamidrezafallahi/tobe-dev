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
DROP INDEX public."IX_Users_Phone";
ALTER TABLE public."Users"
 DROP CONSTRAINT "CK_Users_Phone_E164Shape",
 DROP CONSTRAINT "CK_Users_Email_CanonicalShape";
-- No data rewrite or rollback of the existing Email uniqueness.
