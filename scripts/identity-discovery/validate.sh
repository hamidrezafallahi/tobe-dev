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
for mode in --canonical-fixture --authorization-fixture --identity-change-fixture --class-planning-fixture; do
  TOBE_FIXTURE_PG_PORT="$port" TOBE_FIXTURE_PG_PASSWORD="$password" \
    dotnet run --no-build --project scripts/identity-discovery/IdentityFixture.csproj --configuration Release -- "$mode"
done