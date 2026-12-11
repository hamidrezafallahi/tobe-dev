# User lifecycle — progress
Baseline: 9d814c144d5473241a0705a0a3029a9f7b5a7440
Branch: feature/user-lifecycle-identity-management
2026-12-11 — T02.1-R, T02.2 and T02.3 isolated fixture gates passed; T02.4 decision recorded, operational acceptance open. T03 design started only; no identity writer or authentication behavior activated.
| Phase | State |
|---|---|
| T01 Architecture audit | Static review documented; runtime/catalog and exhaustive non-FK references remain unverified |
| T02 Normalization & database | T02.1-R/T02.2/T02.3 fixture gates COMPLETE; T02.4 technical PASS / conditional T03 development GO / operational NO-GO |
| T03 User editing | T03.1 COMPLETE (isolated); T03.2 creation/identity reservation implemented, shared CI pending; activation blocked |
| T04 Authentication | Not started |
| T05 Lifecycle | Not started |
| T06 Frontend | Not started |
| T07 Security review/tests | Not started |
| T08 Release | Not started |
Read IMPLEMENTATION-PLAN.md, ARCHITECTURE-DECISIONS.md, SECURITY-REVIEW.md and MIGRATION-ROLLBACK-PLAN.md. T02 can begin read-only discovery; migration release blocked on data conflicts, migration fail-closed startup, seed policy, normalization writer compatibility and real PostgreSQL proof. T04 phone login blocked on actual ownership verification. T05 hard-delete blocked on exhaustive dependencies and DB protection. Owner to confirm release policy in light of README freeze, national phone default region, read/export scoping and retention decisions before corresponding behavior changes. No test/CI execution or production changes in T01. Update this file and WORK-REPORT.md after every phase; never mark an unrun test as passed.

## T02.1 gate (2026-12-11)
- Read T02.1-READ-ONLY-DISCOVERY.md and T02.1-PG-PREFLIGHT.sql.
- Initial connector failure resolved on retry. HEAD 6c12a608650a1fc80215d84129614acc37bddef7 and six T01 documents verified before preparing this commit; migration tree and five selected source migration files inspected. Full lineage review and isolated catalog parity still pending.
- PostgreSQL preflight not executed (no authorized isolated database connection); canonical phone/email report requires shared normalizer in T02.2. No measured duplicate counts or schema/catalog parity claims. T02.1 remains OPEN pending isolated execution and targeted migration source review; do not start T02.3 or activate uniqueness until full evidence and remediation decisions exist.

## T02.1-R gate (2026-12-11)
- Source lineage: all 56 main migration Up sources screened; relevant identity columns/indexes and 35 direct FK tuples compared to snapshot. Existing PendingModelChangesWarning suppression and migration fallback recorded as risks.
- Preflight hardened; fixture runner and isolated, non-deploying branch workflow added. Local runtime unavailable; actual execution pending. Read T02.1-R-VALIDATION.md for exact commands.
- T02.1 remains OPEN until successful isolated migration/catalog/SQL validation is recorded. Do not proceed to T02.2 without validation or an explicit documented gate decision. No real account data scan, production change or migration release.

### T02.1-R CI repair (2026-12-11)
- Run 48824959714 at 47f7ec5: FAILED, exit 134; PostgreSQL 16 started, SDK installed, compilation reached runtime but EF Relational 10.0.4 was selected instead of Infrastructure's 10.0.13. FileNotFoundException in AcademicProgramConfiguration before migrations or SQL. No gate passed.
- Fixture project now explicitly references EF Relational 10.0.13; scoped global.json pins observed SDK 10.0.405 with latestPatch roll-forward, and runner enters its directory before dotnet. Application dependencies and both model/migration checks remain unchanged. New CI must be observed.
- Separate NU1903 high severity advisory GHSA-jhxf-6qff-p2jg for transitive Microsoft.Bcl.Cryptography 10.0.2 recorded for dependency security review before release; not suppressed, not fixed here. T02.2 remains blocked pending successful gate.

### T02.1-R second CI attempt (2026-12-11)
- Run 48825832613 / job 150126643671 / 0325b25: FAILED, exit 3. SDK 10.0.405 selected, EF runtime conflict resolved. Logs explicitly show MIGRATION_FIXTURE_COMPLETE: 56 migrations and CATALOG_PARITY_COMPLETE: migration IDs, 35 incoming FKs and identity columns/index.
- SQL aggregate query failed at stdin line 100: corrupted regex string from replacement-string dollar/quote interpolation duplicated SQL suffix. Rebuilt aggregate section from known baseline with literal regex and preserved all hardened guards. Verified one ROLLBACK and one completion marker; three intact phone patterns. Retest required, no gate closure or T02.2 yet.

## T02.1-R final evidence and T02.2 start
- Run 48826366345 / job 150128554641 / 1dd791ca5e112e561992fa438bb097058503ad7d: SUCCESS. Logs confirm MIGRATION_FIXTURE_COMPLETE: 56 migrations; CATALOG_PARITY_COMPLETE: migration IDs, 35 incoming FKs and identity columns/index; GUARD_REJECTED missing-schema, missing-database, wrong-database, privileged-role and rls; T02.1-R_FIXTURE_VALIDATION_COMPLETE. SQL aggregate and synthetic privacy/count assertions passed (script exit 0). T02.1-R isolated fixture gate closed; no production catalog or real account data scanned. NU1903 for Microsoft.Bcl.Cryptography 10.0.2 remains release blocker.
- Added candidate pure normalizer and bounded aggregate report to Application/Common/Identity, pinned phone parser 9.0.45, added focused contract and isolated PG streaming assertions to existing branch CI. No writer integration, auth changes, verification flags, schema migration or real data scan. CI for new code pending. Owner confirmation of IR national policy and conservative mailbox syntax before activation. T02.3 blocked on full T02.2 review and canonical report evidence.

## T02.2 final fixture evidence / T02.3 start
- Run 48828063003 / job 150134633482 / 76b6183ca7bf17985afca6557815ac785ad4b85b: SUCCESS. Logs confirm 56 migrations, 35 incoming FKs/catalog parity, all five preflight guard rejections, T02.1-R_FIXTURE_VALIDATION_COMPLETE, CANONICAL_CONTRACT_COMPLETE: 40 assertions, CANONICAL_POSTGRES_FIXTURE_COMPLETE: 7 rows; aggregate-only assertions passed, and T02.2_CANONICAL_FIXTURE_VALIDATION_COMPLETE. T02.2 candidate implementation and synthetic validation accepted; actual account scan, owner policy approval, operator-grade runner and dependency security review remain release gates. NU1903 Microsoft.Bcl.Cryptography 10.0.2 remains unresolved.
- T02.3: staged non-EF Up/Down scripts plus dedicated disposable rehearsal; no data backfill or active migration registered. Canonical scan under Users lock rejects all unresolved values; backup/restore, constraint/race/rollback/reapply checks authored. CI pending. No rollout until policy, real-data remediation, all-writer normalization/fence, EF migration/snapshot review and startup fail-closed gate.

## T02.3 final evidence / T02.4 decision
- Run 48829047881 / job 150138127211 / 5b6ad56a21da681e4b15ea81558dda5903a42e37: SUCCESS. Logs confirm 56 migrations, 35 incoming FKs/catalog parity, five preflight guard rejections, 40 canonical contract assertions and 7-row PostgreSQL canonical report. MIGRATION_GATE_REJECTED, MIGRATION_CLEAN_SYNTHETIC_FIXTURE_READY, MIGRATION_BACKUP_RESTORE_COMPLETE, six CONSTRAINT_REJECTED markers (phone index twice, phone shape once, email shape once, email index twice), CONCURRENT_PHONE_UNIQUENESS_COMPLETE (one committed, one named 23505), MIGRATION_UP_DOWN_UP_COMPLETE, T02.3_MIGRATION_REHEARSAL_COMPLETE. No fixture gate bypass. NU1903 Microsoft.Bcl.Cryptography 10.0.2 (GHSA-jhxf-6qff-p2jg) persists.
- Source review of staged candidate and current admin/edit/import/error mapper complete within relevant scope. See T02.4-VALIDATION-GATE.md. Technical validation PASS; operational T02 acceptance remains OPEN; conditional go for T03 non-activating development only. No actual EF migration, real user scan, policy approval or release. T03-USER-EDITING-PLAN.md defines T03.1–T03.4; start T03.1 next. Do not enable direct changes to login identifiers, bypass verification or alter master/Production.

## T03.1 implementation
- Status: implementation prepared, targeted CI pending. Baseline fa91ddace9020547749cf70bf0b06d3a269747b7. Read T02.4 gate and T03 plan; conditional development only.
- See T03.1-CONTRACTS-AUTHORIZATION.md. Explicit field presence, identity-change rejection, DB role and state guards, management write transaction and last Director checks implemented in feature branch. Focused API regression job added; no result claimed until logs. T02 operational and T03.3/T04 verification/session gates unchanged. Next verify CI and PG authorization concurrency before T03.2.

## T03.1 API evidence / PostgreSQL gate
- Run 48830977600 / commit 45698a38c8a94b9be2e08d0407f1db0177f0f2d1: both jobs SUCCESS. user-contracts job 150145016350: 39/39 focused API tests passed (SQLite); isolated-postgres job 150145015763: all prior migration, catalog, canonical and rollback markers passed. NU1903 persists. No PG authorization-handler race had been run on this commit.
- Added direct real PG handler contention fixture using separate restored baseline DB; CI pending. T03.2 not started until verified. See T03.1-R-PG-AUTHORIZATION.md. No runtime or schema changes.

## T03.1 closure and T03.2 implementation
- Run 48832028985 / commit 60e65947f5c0bf6143454dd79da8835d8b796704: both jobs SUCCESS. user-contracts 150148704248: 39/39; isolated-postgres 150148704600: PG_AUTHORIZATION_MATRIX_COMPLETE, both last Director races (deactivate/delete and demote/deactivate, one success and one invariant 409 each), PG_STALE_ACTOR_RACE_COMPLETE and T03.1_POSTGRES_AUTHORIZATION_COMPLETE. Existing T02 markers passed. T03.1 isolated technical gate closed; no production readiness implied.
- See T03.2-NORMALIZATION-RESERVATION.md. Shared canonical creation and all-state collision checks for admin/Excel/public registration; no direct identity edit or ownership bypass. Existing test job extended with one focused regression, no extra workflow. Next T03.3 secure change request and verification, coordinate T04 sessions; avoid separate test-only phases unless a material failure requires repair. Operational T02 and dependency gates remain open.

## T03.2 closure / T03.3–T03.4 and T04 development
- Run 48832952819 at 5b8b2f8c7283b0846d8214463ad44569f50d2b9f: both jobs SUCCESS; user-contracts 150151982776 40/40 including canonical deleted/inactive reservation; isolated-postgres 150151983599 T03.1_POSTGRES_AUTHORIZATION_COMPLETE and prior gates. T03.2 candidate creation/reservation technical validation complete. NU1903 remains open.
- Verified dual-channel identity change, pending store, atomic audit/revocation, Excel shared checks and initial verified-phone login/session checks staged. Storage SQL not active; feature off. See T03.3-T03.4-IDENTITY-CHANGE.md. New code CI pending; T03 feature not operationally accepted; T04 begun, remaining security/BFF work listed. No master/Production changes.

- Integrated follow-up: target pending discovery, server logout, revocation for management/password changes; focused end-to-end fixture and existing API/workbook regressions. No additional job. CI pending; T03.3–T03.4 staged, T04 in progress. No live OTP delivery or storage activation.

- Intermediate run 48835188763 at e325c15: PostgreSQL job 150159918507 SUCCESS; API job 150159917889 compiled and ran 40 tests, 37 passed/3 failed solely on stale-token expected 403 vs actual 401 (authentication now rejects revoked/invalid sessions before handlers). Updated the three assertions to 401; direct PostgreSQL handler denial tests remain 403. Added expiry recheck during atomic challenge consumption, rollback if expired during confirmation. Integrated fixture and latest CI still pending.

## T04 authentication hardening / T05 handoff
- Run 48836063887 at 68c9eff: API job 150163037753 SUCCESS 41/41; PostgreSQL job 150163037293 FAILED after all T02 gates and PG_AUTHORIZATION_MATRIX_COMPLETE: missing IRefreshTokenRepository registration in AuthorizationFixture after new revocation code. Registered missing real repository; no guard removed. T03 verified change integration was not reached. T04 additions: bounded per-process 8 attempts/5 min known-account and unknown canonical identifier budget (existing IP limiter unchanged), dummy password verification, digest storage for new refresh credentials, replay chain revocation, refresh-based logout, 5-second passive SignalR session checks and expiry, invalidate challenges after actor/target mutation. Latest CI required. Legacy raw refresh cleanup and multi-replica/distributed limiter, BFF/frontend integration, LiveKit already-issued media grants and operational rollout remain open.

## T05 development
- T05 staged: lifecycle directory, activate/deactivate, inactive restore, audited soft delete, guarded opt-in hard delete candidate. Added one focused API scenario to existing CI; destructive guard not yet exercised. Operational enablement blocked; T04 CI still pending at time of this commit.

## Confirmed CI evidence
Run 48839988475 at 8ae855798c99eebbdfce3f53a39ecf7f08d4c195: both jobs SUCCESS. API 150177014213 42/42; PG 150177014032 T03_VERIFIED_CHANGE_T04_LOGIN_COMPLETE, prior T02 and authorization race markers passed. T03 and T04 staged backend integration validated with synthetic captured delivery; real provider, operational rollout and frontend/media/multi-replica gates remain open. T05 code d1032a968a03bfe01d4e31f5f3fda5ed61c9770f pushed, run 48840794373 in progress. Hard-delete disabled by default and not yet destructively exercised. NU1903 remains.

## T06 development
- T05 CI 48840794373 both jobs passed, API 43/43, operational hard-delete gate remains open. T06 dashboard/login/account security and BFF integration staged; frontend CI pending. See T06-FRONTEND.md. No deploy or migration activation.

- T06 follow-up UX: status/filter controls remain available during failed/slow deleted-list requests; mobile card heading is user identity instead of numeric ID; pagination steps back after removing last item on page; self role edit control hidden; direct credential request uses existing session-ended handling and re-login navigation even if persisted-state purge fails. Frontend-only build pending; no backend rerun.

## T07/T08 release readiness
- T06 CI 48856290771 at e55151d: SUCCESS (npm ci, i18n smoke, Next build), no visual/browser acceptance. T05 CI 48840794373 at d1032a9: 43/43 API and PostgreSQL verified-change markers PASS. T07 self-review identified startup migration fallback/suppressed model drift, seed reset of existing MustChangePassword, vulnerable Bcl package and pinned old .NET images. Source fixes: fail startup on migration error, remove suppression, preserve existing MustChangePassword, explicit Bcl 10.0.16. Existing CI extended only for synthetic hard-delete positive/negative, advisory audit and official image manifests. New evidence pending.
- See T07-T08-RELEASE-READINESS.md. Operational release NO-GO; draft PR only.

## Confirmed T07 evidence / patched image pins
Run 48857401127 at b20984f7927e47d5b47bb54ae22b78de7676d2ac: both jobs SUCCESS. user-contracts 150238772023: 43/43 API tests, IDENTITY_RELEASE_PACKAGE_AUDIT_COMPLETE (no high/critical findings in audited API dependency graph); isolated-postgres 150238772888: T02.3_MIGRATION_REHEARSAL_COMPLETE, T03_VERIFIED_CHANGE_T04_LOGIN_COMPLETE, T05_HARD_DELETE_ISOLATED_COMPLETE (protected row retained; clean row removed; audit committed). Official MCR manifest index digests retrieved from job output; production Dockerfile now pins SDK 10.0.405 and ASP.NET 10.0.16 using those exact index digests. No Docker application image built, pushed or deployed by this change; CI for new head pending. PR #2 open, draft, unmerged, clean and mergeable at reviewed base/head. Technical fixture gates passed; not independent sign-off or real-data/provider/browser proof.
- SDK: mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
- Runtime: mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7
- Do not merge: master push workflow deploys. Remaining release gates: authorized isolated all-state actual data audit, owner confirmation of canonical/retention/read-scope policy, reviewed final EF migration/rollback and writer fence, controlled live OTP test, semantic external dependencies and maintenance fence for hard delete, frontend browser acceptance, deployment topology/session/media decision, independent review and explicit release authorization. No automatic cleanup or actual identity activation. Both operational flags remain disabled by default.

## T08 operator preparation
T08 preparation: operator-only read-only aggregate and catalog runner + local runbook, same shared normalizer and baseline checks, test reuse on existing seven synthetic rows. Added no-push production Docker build and runtime version assertion to existing CI. No final EF migration or production changes; owner policy, actual isolated data, provider configuration, semantic dependencies, browser and independent review remain open. No live credentials requested or accessed.
See T08-OPERATOR-RELEASE-RUNBOOK.md.

## T08.1 — first-release scope (2026-12-11)
Owner reports no real production users and requests a fast close. A real-user restore/audit is deferred on that basis (not independently verified); existing seed/admin/test accounts or other site data may still exist. Do not reset or delete a database. Stop on any incompatible data or schema. The registered EF migration `20261211200000_VerifiedIdentityStorage` uses reviewed candidate SQL without fixture guards or embedded transactions; EF owns the transaction, locks Users during DDL, adds the two identity tables, named shape checks and non-null Phone uniqueness, preserves Email uniqueness and existing FKs. Three new FKs are RESTRICT. There is no data rewrite or automatic verification. All identity schema additions are explicitly SQL-owned, so the EF entity model/snapshot remains unchanged and the migration designer copies the previous model. Down refuses to drop nonempty identity tables; keep all old writers stopped during rollout/rollback. The existing baseline audit remains pinned to 56 migrations; final storage is migration 57. Existing CI is retained, with a focused actual-migration Up/Down check before synthetic fixture data is loaded. Latest prior CI 48858900624 succeeded at efb9724f124394e266d94a5d7fbec86224155705. New HEAD CI and explicit merge authorization are pending. No production operation performed. Both feature flags remain OFF unless separately authorized. Live SMTP/SMS, external dependency/retention proof, browser acceptance and independent security sign-off are not claimed; defer activation, not security checks. Master push deploys automatically.
