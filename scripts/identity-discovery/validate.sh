#!/usr/bin/env bash
# Synthetic integration validation; no external DB, application startup or production credentials.
set -euo pipefail
cd "$(dirname "$0")/../.."
export LC_ALL=C
unset PGHOST PGPORT PGDATABASE PGUSER PGPASSWORD PGSERVICE PGSERVICEFILE PGOPTIONS
for cmd in docker dotnet openssl diff grep awk sort; do command -v "$cmd" >/dev/null || { echo "Missing prerequisite: $cmd" >&2; exit 1; }; done
tmp="$(mktemp -d)"
cid=''
cleanup() { if [[ -n "$cid" ]]; then docker rm -fv "$cid" >/dev/null 2>&1 || true; fi; rm -rf "$tmp"; }
trap cleanup EXIT
password="$(openssl rand -hex 24)"
cid="$(docker run --rm -d --name "tobe-identity-fixture-$(openssl rand -hex 8)" \
  -e POSTGRES_DB=tobe_identity_fixture -e POSTGRES_PASSWORD="$password" \
  -e 'POSTGRES_INITDB_ARGS=--auth-local=trust --auth-host=scram-sha-256' \
  -p 127.0.0.1::5432 postgres:16-alpine)"
for ((i=0;i<60;i++)); do
  if docker exec "$cid" pg_isready -h 127.0.0.1 -U postgres -d tobe_identity_fixture >/dev/null 2>&1; then break; fi
  sleep 1
done
docker exec "$cid" pg_isready -h 127.0.0.1 -U postgres -d tobe_identity_fixture
port="$(docker port "$cid" 5432/tcp | awk -F: '$1=="127.0.0.1" {print $2}')"
[[ "$port" =~ ^[0-9]+$ ]]
(
  cd scripts/identity-discovery
  dotnet --version
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --project IdentityFixture.csproj --configuration Release
)
# Exercise the actual registered migration on the empty baseline, then roll back before legacy fixtures.
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --release-migration
)
# Keep generated admin password only for the subsequent disposable migration rehearsal.

admin() { docker exec -i "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d tobe_identity_fixture "$@"; }
reader() { docker exec -i "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U audit_reader -d tobe_identity_fixture "$@"; }
preflight=docs/architecture/user-lifecycle-identity/T02.1-PG-PREFLIGHT.sql
# Compare only the pinned historical baseline to real history after the release
# rehearsal rolls back. Program.cs separately validates the exact registered
# release inventory and model snapshot, including every post-baseline migration.
baseline_migration='20261209072319_ContentLanguages'
find BackEnd/Infrastructure/Persistence/Migrations -maxdepth 1 -name '[0-9]*.cs' ! -name '*.Designer.cs' \
  | sed 's|.*/||; s/\.cs$//' \
  | awk -v baseline="$baseline_migration" '$0 <= baseline' \
  | sort > "$tmp/migrations.expected"
[[ "$(wc -l < "$tmp/migrations.expected")" -eq 56 ]]
[[ "$(tail -n 1 "$tmp/migrations.expected")" == "$baseline_migration" ]]
admin -c 'SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId"' > "$tmp/migrations.actual"
diff -u "$tmp/migrations.expected" "$tmp/migrations.actual"

# Compare ALL incoming FKs, by actual table, FK column and action, with pinned snapshot inventory.
admin -c "SELECT s.relname,a.attname,c.confdeltype FROM pg_constraint c
JOIN pg_class s ON s.oid=c.conrelid
JOIN pg_attribute a ON a.attrelid=s.oid AND a.attnum=c.conkey[1]
WHERE c.contype='f' AND c.confrelid='public.\"Users\"'::regclass
AND c.convalidated AND cardinality(c.conkey)=1 AND cardinality(c.confkey)=1
AND c.confkey[1]=(SELECT attnum FROM pg_attribute WHERE attrelid=c.confrelid AND attname='Id')" \
  | sort > "$tmp/fks.actual"
diff -u scripts/identity-discovery/expected-user-fks.txt "$tmp/fks.actual"
[[ "$(admin -c "SELECT count(*) FROM pg_constraint WHERE contype='f' AND confrelid='public.\"Users\"'::regclass")" == 35 ]]

# Exact baseline identity column/index shape, including unfiltered email uniqueness and absent phone index.
[[ "$(admin -c "SELECT count(*) FROM pg_attribute WHERE attrelid='public.\"Users\"'::regclass AND NOT attisdropped AND
 ((attname='Email' AND attnotnull AND format_type(atttypid,atttypmod)='character varying(256)')
 OR (attname='Phone' AND NOT attnotnull AND format_type(atttypid,atttypmod)='character varying(30)')
 OR (attname='Id' AND attnotnull AND attidentity='d' AND atttypid='integer'::regtype)
 OR (attname='MustChangePassword' AND attnotnull AND atttypid='boolean'::regtype))")" == 4 ]]
[[ "$(admin -c "SELECT count(*) FROM pg_index i JOIN pg_class ix ON ix.oid=i.indexrelid
JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=i.indkey[0]
WHERE i.indrelid='public.\"Users\"'::regclass AND ix.relname='IX_Users_Email'
AND i.indisunique AND i.indisvalid AND i.indisready AND i.indpred IS NULL
AND i.indexprs IS NULL AND i.indnkeyatts=1 AND i.indnatts=1 AND a.attname='Email'")" == 1 ]]
[[ "$(admin -c "SELECT count(*) FROM pg_index i JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=ANY(i.indkey)
WHERE i.indrelid='public.\"Users\"'::regclass AND a.attname='Phone'")" == 0 ]]
echo 'CATALOG_PARITY_COMPLETE: migration IDs, 35 incoming FKs and identity columns/index'

reader_password="$(openssl rand -hex 24)"
admin -v reader_password="$reader_password" -f - < scripts/identity-discovery/fixture.sql
# Validate exact SQL output; the fixture contains only invented example.invalid identities.
reader -v target_schema=public -v expected_database=tobe_identity_fixture -f - < "$preflight" > "$tmp/report"
for line in 'active|3|0|0|0|0|0|2|0|1|0' \
 'inactive|2|0|1|1|0|0|0|1|1|0' 'deleted|2|1|0|1|0|0|1|0|0|1' \
 'email_raw_exact|0|0|0|0|0' 'email_sql_lower_trim_approx|1|3|1|1|1' \
 'phone_raw_exact|1|2|0|1|1' 'phone_e164_shape_exact|1|2|0|1|1' \
 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'; do
  grep -Fxq "$line" "$tmp/report" || { echo "Missing expected synthetic result: $line" >&2; cat "$tmp/report"; exit 1; }
done
if grep -Eq 'audit@example\.invalid|AUDIT@example\.invalid|Audit@example\.invalid|12025550123|Synthetic fixture|synthetic-not-a-password-hash' "$tmp/report"; then
  echo 'Unexpected identifier or secret in report' >&2; exit 1
fi
# Negative guard tests: nonzero exit AND no success marker.
reject() {
  local name="$1"; shift
  if "$@" -f - < "$preflight" > "$tmp/negative" 2>&1; then
    echo "Expected failure: $name" >&2; exit 1
  fi
  ! grep -Fq 'SQL_PREFLIGHT_COMPLETE' "$tmp/negative" || { echo "False success: $name" >&2; exit 1; }
  grep -Eq 'ERROR: (missing |database/schema, role privileges)' "$tmp/negative" || { cat "$tmp/negative"; exit 1; }
  echo "GUARD_REJECTED: $name"
}
reject missing-schema reader -v expected_database=tobe_identity_fixture
reject missing-database reader -v target_schema=public
reject wrong-database reader -v target_schema=public -v expected_database=wrong_database
reject privileged-role admin -v target_schema=public -v expected_database=tobe_identity_fixture
admin -c 'ALTER TABLE public."Users" ENABLE ROW LEVEL SECURITY'
reject rls reader -v target_schema=public -v expected_database=tobe_identity_fixture
admin -c 'ALTER TABLE public."Users" DISABLE ROW LEVEL SECURITY'
# No mutation by preflight: exact row set remains (fixture provisioning is separate).
[[ "$(admin -c 'SELECT count(*) FROM public."Users"')" == 7 ]]
echo 'T02.1-R_FIXTURE_VALIDATION_COMPLETE'
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$reader_password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --canonical-fixture
)
unset reader_password
[[ "$(admin -c 'SELECT count(*) FROM public."Users"')" == 7 ]]
echo 'T02.2_CANONICAL_FIXTURE_VALIDATION_COMPLETE'

# Stage T02.3 only after all previous gates pass. No application migration is activated.
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --migration-prepare
)
# Full synthetic DB backup before DDL; restore into a NEW database in the same disposable container.
docker exec "$cid" pg_dump -Fc -U postgres -d tobe_identity_fixture > "$tmp/baseline.dump"
docker exec "$cid" createdb -U postgres tobe_identity_restore_fixture
docker exec -i "$cid" pg_restore --exit-on-error -U postgres -d tobe_identity_restore_fixture < "$tmp/baseline.dump"
# Compare synthetic row data + migration history and FK definitions without exposing values.
digest_sql="$(cat <<'SQL'
SELECT md5(coalesce(jsonb_agg(to_jsonb(u) ORDER BY u."Id")::text,'')) FROM public."Users" u;
SELECT md5(string_agg("MigrationId",'|' ORDER BY "MigrationId")) FROM public."__EFMigrationsHistory";
SELECT md5(string_agg(t.relname||':'||c.conname||':'||pg_get_constraintdef(c.oid),'|' ORDER BY t.relname,c.conname))
FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid WHERE c.contype='f' AND (c.confrelid='public."Users"'::regclass OR c.conrelid='public."Users"'::regclass);
SQL
)"
admin -c "$digest_sql" > "$tmp/source.digest"
docker exec "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d tobe_identity_restore_fixture -c "$digest_sql" > "$tmp/restore.digest"
diff -q "$tmp/source.digest" "$tmp/restore.digest"
[[ "$(docker exec "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d tobe_identity_restore_fixture -c 'SELECT (to_regclass('\''public."IX_Users_Email"'\'') IS NOT NULL AND to_regclass('\''public."IX_Users_Phone"'\'') IS NULL)::int')" == 1 ]]
echo 'MIGRATION_BACKUP_RESTORE_COMPLETE: synthetic rows, migration history, FK definitions, baseline index presence'
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --migration-rehearsal
)
echo 'T02.3_MIGRATION_REHEARSAL_COMPLETE'
# Use the separate restored baseline database, NOT the candidate-DDL database.
# Historical dirty fixtures intentionally remain at 56 migrations. Add only the
# additive nullable fields required by the current EF model to this disposable copy.
docker exec -i "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d tobe_identity_restore_fixture <<'SQL'
ALTER TABLE public."Users" ADD COLUMN "IsForeignNational" boolean NULL,
 ADD COLUMN "Username" varchar(64) NULL;
CREATE UNIQUE INDEX "IX_Users_Username" ON public."Users" ("Username")
 WHERE "IsDeleted" = false AND "Username" IS NOT NULL;
SQL
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --authorization-fixture
)
# The preceding authorization run used staged nullable columns only. Verify
# no fixture identity data would be lost, undo that fixture-only schema shim,
# then let the registered TIV2 and PC migrations install the current schema.
docker exec -i "$cid" psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d tobe_identity_restore_fixture <<'SQL'
DO $fixture$ BEGIN
  IF current_database() <> 'tobe_identity_restore_fixture'
     OR (SELECT count(*) FROM public."Users") <> 14
     OR EXISTS (SELECT 1 FROM public."Users" WHERE "Username" IS NOT NULL OR "IsForeignNational" IS NOT NULL)
  THEN RAISE EXCEPTION 'Unexpected historical authorization fixture identity data'; END IF;
END $fixture$;
DROP INDEX public."IX_Users_Username";
ALTER TABLE public."Users" DROP COLUMN "Username", DROP COLUMN "IsForeignNational";
SQL
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --identity-change-fixture
)
# Separate empty database: verify full migration history and the real final startup.
docker exec "$cid" createdb -U postgres tobe_identity_fresh_fixture
(
  cd scripts/identity-discovery
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project IdentityFixture.csproj --configuration Release -- --fresh-final-schema-fixture
)
unset password
