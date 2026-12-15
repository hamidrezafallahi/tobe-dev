# PC-03C — legacy tuition review and preservation
This CLI is **read-only**, not a migration runner. Prefer an isolated restored backup of the reviewed integrated TIV2 + PC04A schema, with a least-privilege SELECT account. The report may contain commercially sensitive titles and amounts; keep it private, outside Git. It does not retrieve student names, contact details, receipt identifiers or payment data. No production connection is required.

Set environment variables `TOBE_FEE_REPORT_CONNECTION` (Npgsql connection string from a secure local source) and `TOBE_FEE_REPORT_DATABASE` (exact intended database name). From repository root with .NET 10:
```sh
umask 077
dotnet run --project scripts/legacy-fee-migration/LegacyFeeMigration.csproj --configuration Release -- --report > legacy-fees-review.json
```
Exit 0 = no automatic-preparation blockers, **not cutover approval**. Exit 3 = review required (JSON still emitted). Exit 2 = invalid target/schema/connection or other failure. Run build separately if a build emits warnings to stdout; use `dotnet run --no-build` for clean JSON.

The CLI verifies exact migration history and database identity, uses REPEATABLE READ READ ONLY and disables silent RLS filtering. It never writes, detaches courses, creates a tariff or changes invoices. No operational apply mode.

## Review and cutover policy

- Existing class override wins and keeps its ID unchanged.
- Otherwise resolve Course+Term, then Course default using the same precedence as the runtime. Copy its exact title, decimal amount and currency into a new class override at cutover. The original course FeePlan ID and row must remain archived; new overrides receive new IDs. Do not copy a tariff merely because it shares a program.
- Different course tariffs under the same program/scope are reported; class-specific overrides preserve each price without averaging, picking the newest or merging. Even identical prices are not automatically promoted to program defaults: doing so could price unrelated classes. Program tariff proposals remain an explicit operator decision.
- Missing tariff is distinct from a zero tariff. Unpriced classes require a policy decision even if no program price exists yet; a future default could silently price them. Duplicate candidate rows, inactive rows still used by the current resolver, invalid scopes/values, missing/deleted targets and missing historical references block preparation. Resolve the identified issue and rerun review; never pick an arbitrary duplicate.
- The report lists all legacy tariffs including soft-deleted rows and the number of invoice-line references, courses without classes, and unassigned classes. Courses without classes need a future pricing/archive decision; unassigned classes need mapping in PC-05. No rows are removed by this stage.
- Report fingerprint binds the ordered source snapshot and decisions. `PrepareOverrides` is a pure factory: it refuses stale review or any blocker and returns new class fee entities, without persisting. The caller at eventual cutover must reread under exclusive maintenance isolation, compare the approved fingerprint, preserve/archive old rows, persist a source-ID to new-ID manifest, and verify exact financial parity before removing any Course link. Do not run early: materializing overrides before cutover would freeze inherited rates. PC-05/06 must still implement the approved operational transaction, data/archive policy and rollback plan.
- The disposable PostgreSQL fixture rehearses copy and hypothetical detachment inside a rollback-only transaction and uses the real runtime fee resolver; existing invoice snapshots and receipts are checked unchanged. This is not a production migration or authorization to deploy.

## PC-05B integrated cutover report

Use the same explicit database identity and read-only credentials on a disposable restored PostgreSQL database at the reviewed migration head:

```sh
umask 077
dotnet run --project scripts/legacy-fee-migration/LegacyFeeMigration.csproj --configuration Release -- --cutover-report > legacy-cutover-review.json
```

The report is a single repeatable-read read-only snapshot. It compares actual incoming Course FKs (including column, schema, delete action and validation) to the reviewed five; includes all class mappings and session plans, the existing fee planner, grade policy sources, public profile metadata, grammar links and historical course audiences. Ordered row digests bind the review to source contents and financial rows without exporting lesson or notification bodies. Treat the report as confidential. Exit 0 means the preparation checks passed, 3 means unresolved review items, 2 means execution/target/schema error. It does NOT mean release approval or permission to detach classes. No CLI apply command exists. The preparation method only creates in-memory fee and weight copies from a fresh matching manifest. Profile/grammar/audience rows require explicit archival/mapping decisions; deleted class history, missing plans, unassigned classes and inconsistent mappings are not automatically corrected.

The existing disposable PostgreSQL fixture exercises preparation, actual FKs, unexpected FK rejection, stale review rejection, manual content/history blockers, runtime fee and grade weights after simulated detachment, and rollback. It never uses the operator connection.

## PC-05B final reviewed staging

The additive migration `20261213140000_LegacyCourseArchive` must be installed on the **disposable restored** database before generating a new report. Old report fingerprints are not valid. No data are automatically migrated by EF Up. The archive is intentionally SQL-owned, not an operational EF repository, and retains source IDs independently of future Course removal. Its downgrade rejects populated archive/grammar links.

The only writer entry point is a **rollback-only** rehearsal. It refuses any target except a loopback PostgreSQL instance named `tobe_identity_restore_fixture`. Use a disposable restore with local write credentials, not a production host, tunnel or forwarded production connection. Disable other writers. The rehearsal checks the exact registered schema and locks affected tables inside the transaction; it never commits, and it checks the full fingerprint after rollback.

1. Generate a fresh `--cutover-report`. Exit 3 is expected when explicit reviews are needed. Resolve structural blockers in the disposable dataset with reviewed decisions, then regenerate the report; do not override structural blockers.
2. Create a confidential review file, using the exact report fingerprint and actual source IDs. The following is illustrative only; include every profile, linked lesson and historical Course audience exactly once. Every field must be explicit.
```json
{
  "sourceFingerprint": "<fresh 64-character fingerprint>",
  "profiles": [
    {"profileId": 10, "programId": 20, "copyAsDraft": true},
    {"profileId": 11, "programId": 20, "copyAsDraft": false}
  ],
  "grammar": [{"lessonId": 30, "programId": 20}],
  "archivedAudienceIds": [40]
}
```
3. Run only on the named isolated restore:
```sh
umask 077
dotnet run --project scripts/legacy-fee-migration/LegacyFeeMigration.csproj --configuration Release -- --rehearse-reviewed review.json > cutover-rehearsal.json
```
Copy-as-draft is allowed for one source per empty target Program, never overwriting or publishing; other sources are archived verbatim. Existing published Course profiles remain published. Grammar mappings require the owning Program, matching language and CEFR and no conflicting existing association. Deleted lessons may be explicitly archive-only (null ProgramId). Existing Course links, class IDs, notification audience IDs, financial rows and all original source rows remain intact. Archive captures legacy rows and approved decisions and original-to-copy fee/grade IDs; the archive itself is rolled back with the rehearsal. PostgreSQL sequences may advance despite rollback; no persisted rows are changed.

No operational apply, automatic publication, detachment, archive deletion, or production command exists. The next phase must reconcile real restored data and approve coordinated consumer cutover before persistent migration. Treat all reports, reviews and archive contents as confidential.

## PC-05C — integrity and billing reconciliation

The report format is now version 3. Regenerate the report and review fingerprint using the current code. It binds the reviewed source to row counts and canonical SHA-256 evidence for academic, financial, user, public-content and historical tables (including soft-deleted rows); no raw row bodies or credentials are exported by the integrity evidence. Existing report fields remain confidential.

The same `--rehearse-reviewed review.json` command now also performs full reconciliation inside the guarded rollback transaction. It locks the reviewed source/protected tables, proves the original rows and archive payloads match, verifies exact original-to-copy provenance, checks draft content and reviewed grammar mappings, and compares actual fee and grade-weight resolvers for every non-deleted class. It then **temporarily** clears legacy Class.CourseId on the disposable restore only, repeats the integrity and resolver checks and rolls back. The returned JSON contains the staging summary and integrity evidence (program/class counts, protected table counts/digests, financial totals by currency and deleted flag, checked class count, simulated detachment count and parity flags). Financial sums are recorded separately for gross invoices, discounts, net invoices, line snapshots, payments and credit notes; invoice/payment digests also preserve IDs, statuses and every historical field. Actual public PostgreSQL FK constraints are scanned for orphans, expected core FK names must exist, and logical duplicate enrollment/session-start/attendance/present-participant keys and cross-parent references are checked. No monetary difference or unexpected row change is accepted. A changed source, invalid relationship, incomplete archive or mismatch prevents a successful result. Exit 3 includes a controlled reconciliation diagnostic for integrity failures. Exit 0 means the supplied disposable restore passed the rehearsal and rollback, not production release approval.

Operator evidence required before PC-05D: take a reviewed backup, restore it into an isolated PostgreSQL instance named `tobe_identity_restore_fixture`, migrate only the restore to the reviewed schema, stop competing writers, produce a fresh report and resolve any reported structural/explicit review blockers on the restore. Use the existing review JSON and command above. Keep the report, reviewed decisions and successful reconciliation output with the backup identity and migration history. Do not copy production credentials or report contents into CI/logs. CI uses synthetic records only; actual restored-data sign-off must be performed separately.

## PC-05D — cutover readiness (no apply)

Run the read-only inventory against the isolated restore with the existing connection environment variables:

```bash
dotnet run --project scripts/legacy-fee-migration -- --readiness-report
```

The report is tied to the same version-3 source fingerprint, lists incoming Course foreign keys, remaining legacy class/fee/weight/profile/grammar/audience rows, data blockers, currently public legacy placement IDs, route candidates and outstanding release gates. It returns 3 deliberately because inventory is not destructive-change authorization. Invalid target/schema/query errors return 2. Keep the report private; no names, contact details or private learner records are exported by this report.

The existing `--rehearse-reviewed review.json` command now also captures the actual REST catalog/placement application handlers and bounded MCP program/class handlers before and after simulated detachment. It checks full cursor coverage, canonical paths, class IDs, availability, seats, level, format, delivery mode and current fee parity. Losing or gaining visibility is flagged, not automatically accepted. It also checks each published legacy URL for a compatible published Program, matching language and level, and no remaining legacy open classes. Even compatible pairs are candidates only; they still require explicit route approval. No redirect configuration, publication or durable write occurs. The command returns 3 with rolled-back evidence when readiness blockers remain; exit 0 only means the data and public comparisons passed on the disposable restore. The report never authorizes physical removal. Preserve the actual backup identity, review, migration history and rehearsal evidence for PC-06. Do not use a production connection or forwarded production port.

The synthetic fixture exercises an existing public legacy class whose copied Program remains a draft (loss must be reported), and a separately published compatible target (placement and REST/MCP parity, but explicit route review still required). Neither case persists changes. Frontend links prioritize a still-present CourseId over ProgramId so that a dual-linked class is not linked to a Program page which excludes it.

## PC-06C — final schema candidate (transactional DDL rehearsal only)

After preparing the version-3 report and reviewed decisions on the **isolated disposable restore** named `tobe_identity_restore_fixture`, run:

```bash
dotnet run --project scripts/legacy-fee-migration -- --rehearse-final-schema review.json
```

This command uses the same fixed loopback/restore guard, exact migration history, reviewed source fingerprint, maintenance locks and reconciliation as the previous rehearsal. It stages the reviewed copies and archive, validates the old runtime resolvers before/after simulated class detachment, and then rehearses restricted PostgreSQL DDL inside the **same rollback-only transaction**. No operational apply or EF startup migration is registered. The current EF model cannot operate against the final schema; never point the deployed app at it. Public and SEO blockers remain in the returned result. Exit 3 is intentional even if the SQL evidence passes; inspect `result.Schema`, `result.Reconciliation.Readiness`, `rolledBack` and `PhysicalRemovalAuthorized` (always false). Exit 2 indicates a target/schema/SQL failure. A source change or integrity mismatch fails closed.

Final schema design:
- Drop operational `Courses` and `CoursePublicProfiles` after exact archived source payload coverage; remove `CourseClasses.CourseId` and `GrammarLessons.RelatedCourseId`. Require every class to have a ProgramId, positive planned session count and 15–240 minute duration. Invalid or unmapped historical rows are blockers, never auto-filled.
- Keep every original FeePlan and grade-weight row and ID, even deleted rows, with all financial/audit fields unchanged. Rename former CourseId to `ArchivedCourseId`, remove Course FKs, and constrain the final scope to exactly one valid positive ID. The archive ID is historical provenance, not a new operational catalog entity or ProgramId. The future EF model must exclude archived scope from operational lookup/write paths and keep it available for explicit history only.
- Create a validated `InvoiceLineItems.FeePlanId` FK to FeePlans with ON DELETE RESTRICT and an index. Existing nullable fee references remain nullable; any non-null orphan blocks the rehearsal. No invoice or payment record is rewritten.
- Guard archived fee/weight rows against insertion, mutation and deletion in the final schema; seal the source archive and reject truncation. These are database integrity controls for ordinary SQL, not protection against a privileged operator dropping/disabling them.
- Use only RESTRICT DDL (no CASCADE). Compare normalized row digests before/after, archive payloads, remaining physical FKs and historical invoice reference counts; test FK/immutability failure and rollback. Existing synthetic fixture also verifies an unexpected dependent view blocks DDL. Final schema and data are rolled back; the old manifest fingerprint must match. PostgreSQL sequences may advance.

Production cutover is a separate approved release: review actual backup/restore and public route plan, coordinate writer shutdown and backup, implement the final EF snapshot/model and Program-only handlers against this candidate schema, reconcile the fresh source inside the maintenance transaction, apply the reviewed transfer and final DDL atomically, validate the final app/MCP/SEO on the restored candidate, and approve release separately. Do not copy the candidate SQL into an automatic startup migration without the data gate. After a durable destructive cutover, use forward recovery or reviewed backup restoration, not a blind EF Down. The current code provides no persistent apply command. Hard-delete remains conservative when historical JSON is populated until the identity dependency policy is explicitly reviewed.

## PC-06D — reviewed durable legacy URLs

Keep the existing `LEGACY_COURSE_REDIRECTS=courseId:programId,...` configuration for reversible 307s during transition. A source must still be public, map to the owning published Program, match language/level and have no remaining open legacy classes. An absent approval or unavailable/incompatible target preserves the existing source URL. This configuration is not a permanent migration.

After a successful `--rehearse-final-schema review.json` on the fixed disposable restore, inspect the result's `Reconciliation.Readiness.Routes`, all other blockers, and `Reconciliation.Staging.ReviewFingerprint`. Prepare a separate route approval JSON (example values are placeholders):

```json
{
  "sourceFingerprint": "<exact review.json SourceFingerprint>",
  "reviewFingerprint": "<exact Reconciliation.Staging.ReviewFingerprint>",
  "routes": [{ "courseId": 123, "programId": 45 }]
}
```

Include every originally public legacy Course exactly once, including explicitly reviewed many-to-one destinations. Resolve incompatible, missing or unpublished target, lost/new/changed placement and REST/MCP parity blockers first. Never infer a mapping from equal numeric IDs. Run:

```bash
dotnet run --project scripts/legacy-fee-migration -- --review-redirects review.json routes.json
```

The command reruns the guarded final-schema rollback rehearsal, validates the exact approval set against current source/review fingerprints and returns only a version-1 JSON manifest on stdout (camelCase, numeric source/target IDs, reviewed language/level). Exit 0 means the artifact validated, **not** release approval. Save the output securely as a release artifact (use a temporary file and move it only after successful exit; build output must not be mixed into JSON). Keep the original review and rehearsal evidence with it. No operational apply or publication occurs.

### Final release configuration (do not enable yet)

Once PC-06E aligns the actual EF model, removes the operational Course catalog and completes approved real-restore validation, mount the exact manifest as a read-only server-side file and set:

```env
LEGACY_COURSE_REDIRECT_MODE=final
LEGACY_COURSE_REDIRECT_MANIFEST=/run/config/tobe-legacy-routes.json
```

Do not put the manifest in public/static assets, expose it to browsers, or derive it from request inputs. The deployment owner protects the file from replacement; the runtime validates its schema/fingerprint format, not a cryptographic signature of human approval. Keep the durable artifact through redeploys and backup recovery. The production compose/release mount is a PC-06E prerequisite, not created or enabled by this change.

Final mode requires a successful empty `GET /api/PublicCourses` compatibility catalog (not 404, malformed response or outage). PC-06E must retain that empty read contract after physical removal or replace this guard with an equally explicit retired-catalog contract. Only reviewed IDs receive 308 to the exact published Program; unknown IDs return 404. Missing/unpublished/language-changed destination or catalog failure fails closed rather than guessing or silently treating an approved URL as gone. A target may temporarily have no open classes at the reviewed level after cutover; the Program landing page still remains the permanent destination. Preserve the target's publication and language over time. 308s may be cached by browsers/crawlers; reverting the setting does not recall cached permanent redirects.

The retired catalog root redirects to /programs with only valid level/lang filters, and sitemap excludes the retired root and old detail URLs. Canonicals/structured data remain on actual Program pages. During transition old public pages remain discoverable from the Program catalog and home; shared main navigation points directly to Programs. Final mode is tested with the existing isolated API and standalone frontend, simulating the retired empty catalog by unpublishing synthetic legacy profiles (not physically dropping tables). Real final EF/API compatibility and approval still remain.

## PC-06E — runtime integration gate

The final-schema rehearsal now includes `Schema.RuntimeModelCompatible` and `Schema.RuntimeModelBlockers`. These compare the actual registered relational EF model against the physical candidate after DDL, including tables, mapped columns, nullability and validated foreign key names. They also require the model to map ArchivedCourseId and the invoice-line fee FK. These checks are a necessary condition, not a complete EF compatibility or release certificate. The current legacy application is expected to report blockers. Do not ignore them or reinterpret the green SQL fixture as a green final application.

At the earlier rehearsal stage the legacy binary refused the retired schema and Program-only writes were opt-in. The continuation below supersedes that temporary runtime configuration. The current integration test uses actual Program-only REST writes and the official MCP SDK with real scoped repositories on a disposable database. None of these changes executes a production cutover.

### Final EF model verification (PC-06E continuation)

The rollback-only final schema rehearsal now verifies the explicit FinalProgramDbContext and its corresponding snapshot against the real PostgreSQL DDL. It compares all mapped tables/columns/FKs, uses EF migration model differ to require zero snapshot drift, materializes class/program/grammar and immutable historical fee/weight rows, and verifies invoice reference preservation. It invokes real application read handlers and Program/MCP discovery after removing the old tables in the transaction. The new evidence fields distinguish legacy runtime blockers from the final-model, snapshot, public-read and application-read parity results. The legacy context, old snapshot and all existing rehearsal/export commands remain intact. The PC-06E continuation now registers FinalProgramDbContext as the ordinary API context. The API refuses the old or incomplete schema before seeding and no longer automatically runs academic migrations at startup. Legacy repository registrations are restricted to isolated historical fixtures and migration tooling. The runtime has no ProgramOnlyWrites configuration switch.

### Persistent validation on an isolated restore only

After obtaining an explicitly reviewed source and route approval, the existing migration tool can now persist the same verified transfer and restricted DDL on the fixed disposable restore:

```bash
dotnet run --project scripts/legacy-fee-migration -- --apply-final-schema-to-disposable-restore review.json routes.json
```

This command accepts only the existing fixed database name `tobe_identity_restore_fixture` on loopback `127.0.0.1`. It validates source fingerprints, exact mappings, financial and foreign-key evidence, final EF parity, and reviewed public routes within the transaction before committing. A failure disposes the uncommitted transaction. Successful output is evidence for an isolated restore only; it is not permission to migrate or deploy production. Keep the approved route manifest and evidence with the restore backup.

The normal API requires the final physical schema and matching snapshot. Fresh installation and the reviewed production migration/history process must still be completed and validated before merging this continuation. Legacy source types and historical fixtures are not yet fully retired. Do not deploy this candidate on a legacy database.


## PC-06E — final migration registration and explicit installation

The final runtime now requires migration identity `20261213230000_FinalProgramCutover` as well as the reviewed physical schema and the latest reviewed historical migration (`20261213150000_StudioArticleIntegration`). Generic EF Up/Down for the final cutover deliberately fail: only the reviewed transfer tool may perform its destructive DDL. It records the final EF history row in the same transaction, after all financial, source, schema and public-route checks pass. Rollback rehearsals still do not record history. All previous migrations remain unchanged.

For a new **empty, dedicated** database only, the installer validates the explicit endpoint and database identity, applies the reviewed historical migration inventory, requires no operational data, and uses the same reviewed final cutover with an empty mapping before API startup:

```bash
dotnet run --project scripts/legacy-fee-migration -- --initialize-empty-final-schema <host> <port> <database> --confirm-empty-database
```

For an existing database, the operator must first obtain and independently validate an authorized backup in isolation, explicitly review the source fingerprint and route manifest, schedule maintenance with application writes stopped, and receive release approval. Only then is the explicit release entry point appropriate:

```bash
dotnet run --project scripts/legacy-fee-migration -- --apply-reviewed-final-schema review.json routes.json <host> <port> <database> --confirm-backup-and-restore-reviewed
```

Both commands use the existing environment variables for the connection and expected database. The confirmation argument is an operator attestation, not automatic proof of backup validation or deployment authorization. The endpoint must match exactly; the tool checks the live database identity, exact reviewed migration inventory, source fingerprint and mappings under locks, and commits only after final model and integrity validation. Do not run these commands against production before explicit owner approval. If any future parallel migration changes the reviewed schema (including Studio lifecycle work), reconcile its exact migration inventory, snapshots and protected-table evidence before release; never bypass the reviewed tail guard.

The isolated PostgreSQL workflow now exercises persistence of the final migration on the synthetic restored database and a separate fresh database through the actual infrastructure and startup seed. These are synthetic acceptance checks, not a validation of the real production backup. Full legacy source isolation from Domain and historical application handlers remains a separate outstanding part of PC-06E; the obsolete Course dashboard and its client type are removed. Preserve public route compatibility until the reviewed manifest is activated.
