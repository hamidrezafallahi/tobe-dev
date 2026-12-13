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
