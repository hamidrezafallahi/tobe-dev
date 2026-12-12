# Program → Class simplification
Status: Phase PC-01 candidate, not approved for deployment.
Base: afee71d669709128f4f5bde44da8032df6767e68

Target: AcademicProgram → CourseClass → ClassSessionOccurrence. Course is legacy only until final cutover.

## PC-01 — expand
- Direct nullable ProgramId FK and class-specific planned count/duration. Existing Course FK and APIs remain intact.
- Backfill nominal defaults from Course, not actual occurrence count. Legacy free classes are not silently assigned.
- Staff create API accepts explicit ProgramId, level, planned count and duration. Legacy callers remain supported. New direct classes require a class-specific FeePlan until program fees are implemented; they are not yet listed through the public catalog.
- No changes to registration, invoices, schedules or public URLs. No scheduler cap enforced at this stage.
- Down refuses PostgreSQL rollback if class fields differ from their legacy source. Backup/forward recovery required in that case.
- Identity discovery inventory stays pinned to its original baseline; explicitly excludes this later migration.
- Build, focused tests and disposable PostgreSQL rehearsal required before release.

## Remaining gates
1. PC-02: add program/class editing UX, independent level selection, plan update and schedule generation with explicit start, term boundary, cancellation/makeup and concurrency rules. Preserve existing occurrence identities.
2. PC-03: program/term and class fee resolution; migrate old per-course prices to class overrides when necessary. Detect conflicts and preserve existing issued invoice amounts and references.
3. PC-04: move public metadata to programs, preserve per-level SEO content/URLs or deliberate redirects, adapt public catalog, search, placement and structured data.
4. PC-05: inventory and map all legacy classes (including free classes), courses without classes, distinct content and fee plans. Review collisions and establish mapping with backups. No silent loss or guessed mapping.
5. PC-06: remove legacy Course APIs, model and references only after verified migration, authorization, compatibility and rollback gates. Audit reports and user stories; verify fresh DB and upgraded DB. No merge/deploy until all gates pass.

## PC-01 migration validation correction
The identity release fixture was pinned to VerifiedIdentityStorage as the last registered migration. Preserve the exact 56-migration baseline, verify the explicit subsequent sequence (identity then direct class), and retain the EF pending-model guard. Exercise DirectProgramClass on synthetic legacy rows in the disposable PostgreSQL fixture, including nullable defaults, free classes, original-column digest, FK/index, rejection of lossy rollback and successful safe rollback before continuing existing identity checks. CI success is required; this change does not constitute a production rehearsal.

## Restored identity fixture compatibility
The historical authorization/race tests still use the exact 56-migration baseline. Before the final identity-change/hard-delete stage, upgrade only the guarded restored PostgreSQL fixture via the actual registered identity and direct-class migrations, rather than installing staged identity SQL against an outdated catalog. The hard-delete schema inventory must remain fail-closed. The fixture also introduces and removes a synthetic unknown column to verify HTTP 503, then requires HTTP 409 for protected history and successful deletion for a clean synthetic account. No production service or security policy is changed.

## PC-02A — class plan editing foundation
PC-01 verified on 7a8e1d9702e4c64acb461d5b62e1811de2836fed: both catalog and PostgreSQL CI passed. PC-02A adds optional plan fields to existing class PUT, preserves omitted values for old clients, prevents changing a previously assigned program before billing/public migration, permits explicit assignment of a free class, rejects reduction below already existing non-cancelled occurrences, and uses the class plan in classroom progress. No schema change in this slice. Concurrency-safe generation, syllabus persistence, direct-program admin forms, scheduling UI and tests remain required before PC-02 completion. Existing occurrences are never rewritten by this slice.

## PC-02B — direct-program class forms and class syllabus
PC-02A verified at af737e9e0070d61698aa9b1346b2766f526c5313 (both workflows passed). Add nullable class-owned SyllabusSummary (max 2000) with additive backfill, independently editable via create/update API; null/omitted update preserves the value and blank clears it. Registered PostgreSQL fixture validates copy, null cases, preservation and guarded rollback, and the restored identity fixture upgrades to the new reviewed head. Existing Course ownership, invoices and public catalog are unchanged. The new class creation UI uses direct Program selection; existing free and legacy classes remain editable. Scheduling limits/concurrency remain PC-02C/D. No deployment approval.

PC-02B UI: new class creation selects an active Program, independently selects CEFR level and class plan, and writes via POST Classes (no Course creation path). Program screen shows direct classes and links to filtered class management; legacy course/public-page controls are in an explicitly temporary collapsed section to retain transition access. Existing program links remain locked until later cutover. Existing classes without a program can be assigned a program with a complete plan; omitted numeric values preserve legacy data. New class fees/public publication remain transitional as stated in UI. CI includes a focused payload contract and existing frontend build/i18n checks.

## PC-02C — class-owned generation and concurrency
PC-02B confirmed at 5256665bb31493ecfb912661dbb38162b434eefa (all three workflows passed). Classes with PlannedSessionCount now use the class-wide non-cancelled count (including make-up and completed sessions), not the window count. A cancelled row frees one slot but its timestamp and sequence remain reserved; replacements receive new sequence numbers. Generation accepts optional UTC date, defaults to today, rejects past dates, clamps to open term boundaries (inclusive end), and limits the batch to 1–12 weeks and remaining plan. New sessions must match class duration if defined; incompatible weekly schedules are rejected rather than silently rewritten. Existing records, attendance and historical duration are preserved. Legacy classes with no plan retain the old rolling-window behavior. A planned class can have fewer generated sessions if its term/schedule does not fit the plan; RemainingSessionCount reports this. Direct generation now enforces assigned-teacher ownership and active role; batch generation returns per-class failures instead of hiding them. A PostgreSQL transaction advisory lock serializes generation (single and bulk), class plan updates/deletion, weekly schedule changes, term updates/status, make-up/cancellation, and live-session opening. SQLite uses its serializable writer transaction. The intentionally coarse database-wide lock is a first correctness implementation; measure contention before production and consider finer-grained locks later. Other external SQL writers are not covered. No new migration. Added focused API regression tests and an isolated PostgreSQL contention test using actual handlers and separate connections. PC-02D still needs the scheduling UI and browser integration, including start date and remaining-count display.
