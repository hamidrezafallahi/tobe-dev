# User lifecycle — progress
Baseline: 9d814c144d5473241a0705a0a3029a9f7b5a7440
Branch: feature/user-lifecycle-identity-management
2026-12-11 — T02.1-R isolated fixture gate passed; T02.2 candidate normalization and report core started. No identity writer or authentication behavior activated.
| Phase | State |
|---|---|
| T01 Architecture audit | Static review documented; runtime/catalog and exhaustive non-FK references remain unverified |
| T02 Normalization & database | T02.1-R COMPLETE; T02.2 candidate fixture gate COMPLETE; T02.3 staged SQL/rollback rehearsal prepared, CI pending; T02.4 not started |
| T03 User editing | Not started |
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
