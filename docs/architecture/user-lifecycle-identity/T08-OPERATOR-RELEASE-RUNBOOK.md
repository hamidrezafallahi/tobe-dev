# T08 — final release preparation / operator handoff
Status: NO-GO for merge/deploy. PR #2 draft. Parent 3777433fde45baecfc73b5216ca0113d9cbfb5ff. No real data accessed, no live provider call, no final migration registered.
## What is delivered now
- Operator read-only canonical audit, using exactly the shared candidate normalizer and 56-migration / 35-FK baseline. It takes no production connection string, only loopback PostgreSQL 16 isolated copy named tobe_identity_audit_copy, dedicated audit_reader. Explicit acknowledgement required; a database name or loopback address is NOT proof of isolation. Do not tunnel/port-forward production. No application startup, seed or migration. Reject privileged membership, mutation grants, RLS or substituted audit tables. Compare actual identity catalog/history/FK subset and report all states in one repeatable-read read-only snapshot. Bounded 100k rows and query/time budget. Output aggregate counts only, no identifiers, IDs, secrets, database name or raw exception. Exit 0 = candidate values and baseline catalog pass, 2 = complete report with blockers, 1 = no valid report. Even 0 is not release authorization or complete semantic dependency evidence. Synthetic fixture validation and production image build added to existing CI; pending.
## Owner/operator action (not in GitHub Actions)
Use an approved local, network-isolated PostgreSQL 16 restore of representative data; minimize access and use approved encrypted storage. Restore/role provisioning performed by authorized operator, never in the application or in CI. Ensure no application clients or production endpoints can reach this copy. Preserve real canonical equivalence in the report; masking each row independently would conceal collisions. Never upload backup, raw PII, secret or credentials to GitHub or chat.
Create fresh restricted role on isolated instance with LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS; set a unique password interactively using psql \password, no literal password in shell history. Revoke inherited/public CREATE or DML on audit tables as needed on COPY only; grant CONNECT on tobe_identity_audit_copy, USAGE on public, SELECT ("Email","Phone","IsActive","IsDeleted") on public."Users", SELECT on public."__EFMigrationsHistory". No broader read/write role. Check access to catalog. Run from repository scripts/identity-discovery directory at reviewed commit; Linux bash:
```bash
cd scripts/identity-discovery
dotnet build IdentityFixture.csproj -c Release
umask 077
read -r -s -p 'Isolated audit-reader password: ' TOBE_AUDIT_PASSWORD; echo
export TOBE_AUDIT_PASSWORD
export TOBE_AUDIT_PORT=54329 # replace with independently verified isolated local port
export TOBE_AUDIT_CONFIRM=ISOLATED_COPY_READ_ONLY
dotnet run --no-build -c Release --project IdentityFixture.csproj -- --operator-audit > identity-audit.local.json
status=$?
unset TOBE_AUDIT_PASSWORD TOBE_AUDIT_PORT TOBE_AUDIT_CONFIRM
printf 'Audit exit: %s\n' "$status"
```
Keep aggregate JSON outside repository after run (or redirect directly to approved private directory). Never share raw records. Exit 1: fix target/grants/limits and repeat. Exit 2: inspect aggregate and resolve using explicit authorized per-account decisions on isolated copy; no generic cleanup. Exit 0: confirm report scope and freshness with owner, then authorize final migration preparation, not apply.
## Migration design handoff
No final EF migration in this commit: policy approval and real report remain prerequisites. Existing staged up/down and identity-change-storage SQL are rehearsal artifacts, not production migrations. After approval: add reviewed EF entity/config mappings for the two identity tables (or documented raw-SQL migration ownership), snapshot, exact unique Phone index and shape checks with named constraints, preserve existing email index and FKs; canonical preflight under all-writer maintenance fence; no automatic normalization of unresolved records. Generate and review Up/Down SQL, rehearse on isolated copy, rollback before enabling. Down must not silently discard verified bindings or pending requests; after activation prefer forward correction and owner-approved recovery. Audit and hard-delete expected catalogs must be updated for final storage ownership. Existing startup auto-migration must be coordinated with deploy maintenance, never rely on startup to resolve data conflicts.
## Owner decisions required
- Confirm default IR region and ASCII email policy; legacy invalid addresses and inaccessible old mailbox recovery; no auto-verification of existing phones.
- Confirm retention/hard-delete external dependencies (LiveKit, media, backups, audit/JSON references), current broad read/export policy, and maintenance fence; feature flag remains OFF.
- Approve staging topology, rate limiting, refresh concurrency and session/media revocation strategy.
- Supply configured TLS SMTP and Kavenegar via secure staging secrets (no key in Git); test dual-channel delivery using controlled account. Existing challenge flag remains OFF.
- Browser acceptance in Persian/English, RTL/LTR, phone/desktop, real staging. Independent pinned-HEAD security reviewer and explicit owner approval after complete CI and real-data gates.
No merge until all gates resolved. Master push deploys automatically.
