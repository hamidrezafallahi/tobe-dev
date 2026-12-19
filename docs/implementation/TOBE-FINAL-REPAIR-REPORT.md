# TOBE consolidated targeted repair report

Local release/content-authoring follow-up: [Persian release guide](LOCAL-RELEASE-FA.md), [MCP input and authorization contract](../mcp/CONTENT-AUTHORING.md). Historical root repair logs were moved to `.artifacts/repair-logs/` (ignored local artifacts). Current follow-up tests: 16 focused MCP cases passed, zero failed/skipped, including isolated PostgreSQL OAuth/consent; offline release contract and frontend typecheck passed. No production deployment or registry/image publication was performed.

## Implemented

- Repaired the reported 43 Application build errors and cascading Infrastructure/API/test contract errors. Registered one AppDbContext and retained the independent MCP identity database.
- Removed educational runtime cutover switches, archived-course dependencies, Program routes/profile editors, and obsolete fee/redirect migration tooling. Migrated test arrangements and browser smoke scripts to Course → Class and the authoritative class endpoint.
- Removed CreateClassFromCourse and its A1/one-session/60-minute defaults. Administrators supply educational level, term, capacity, session count/duration, teacher, modes and syllabus. Restored the Persian online-room marker using UTF-8.
- Serialized enrollment, status changes, transfers, waitlist acceptance and settlement with the existing database transaction/advisory-lock scope. Failed scopes clear tracked changes. Preserved enrollment history, class materials, notifications and financial relationships.
- Aligned administrative/public course pages, placement selection, fees, revenue grouping/export, grammar associations, navigation, public links and MCP discovery with Course/Class. Preserved official MCP SDK, scope/resource authorization, OAuth guards and Content Studio lifecycle.
- Reused PaymentProviderSetting and PaymentTransaction. Implemented credential encryption via ASP.NET Data Protection; authorized settings and readiness checks; provider-independent initiation/verification; Kartik server-side verification, raw-body signed webhook validation, duplicate handling, amount/currency checks, reconciliation, atomic financial audits and invoice/enrollment updates. Stored invoice principal separately from Kartik's unique payable amount. Production sandbox-success guard remains enforced.
- Added local nginx template routes for MCP transport and OAuth discovery in both workspaces. Added explicit trusted-proxy configuration. No server reload, deployment, commit, push, branch, PR or CI action occurred.

## Validation

- Backend solution: build passed, zero errors; existing analyzer warnings remain.
- Selected backend regressions: **64 passed, 0 failed** (repair-final-tests.log). Covers catalog/class contracts, CEFR, fee precedence/isolation, grammar association, broadcasts, revenue, public visibility, payments/crypto/signatures, transfers/waitlists, official MCP discovery/calls, portal reads and Content Studio durable article lifecycle.
- Four existing frontend contract scripts passed; billing/scheduling browser scripts passed syntax checks. Full test suite and live browser workflows were deliberately not run.
- Frontend TypeScript check and production build passed (repair-final-typecheck.log, repair-final-frontend.log). Next.js emitted a security-upgrade notice on the initial build attempt; the retry completed without changing dependency versions. Backend-host fetch warnings during static generation do not establish end-to-end availability.
- PostgreSQL fixture runner compiled with zero errors. EF reports **no pending model changes** against the generated application baseline. Independent MCP migrations remain intact.
- Generated baseline migration/snapshot and idempotent review SQL: [TOBE-FINAL-BASELINE.sql](TOBE-FINAL-BASELINE.sql). SQL generation does not establish successful database migration.
- Git whitespace check passed. Runtime/test/operational searches found no remaining retired Program API/model/cutover dependencies; unrelated Program.cs entry points remain.

## Operations and external acceptance

- Official Kartik contract: https://kartik.club/docs (discovered from https://kartik.club/). No guessed endpoint or simulated live payment was used.
- Configure Kartik through the Director/Developer payment settings page. The API key and webhook secret are encrypted and never returned. Enabling checks the documented /me endpoint. Production requires live credentials and rejects test payments.
- Set Smtp:SiteUrl to the public HTTPS origin. Set the merchant webhook URL to /api/payments/kartik/webhook. Browser callbacks use /dashboard/payments/callback; reconciliation uses POST /api/payment-providers/reconcile.
- Persist and protect the payment encryption key ring across restarts/API instances using DataProtection:KeyRingPath and an appropriately secured persistent directory. Configure ReverseProxy:KnownProxies with the actual nginx proxy addresses; the implementation does not trust arbitrary forwarded headers.
- Docker Desktop started successfully (Engine 29.5.3). A disposable PostgreSQL 16 container passed fresh baseline migration, actual startup initializer/seeding, model/snapshot comparison, repeat startup and independent-connection class-planning concurrency checks. Idempotent SQL replay completed with exit 0. No Programs, CourseClasses or cutover archive tables exist in the resulting schema. The disposable container was stopped/removed after validation.
- Both development and production nginx templates passed nginx -t using nginx:1.27-alpine, network disabled, localhost-only dummy upstream names, and a temporary self-signed fixture certificate. Only existing listen/http2 deprecation warnings remain. Temporary certificate/key files were removed. No production service was started/reloaded.
- PostgreSQL exposed a design-time/runtime Npgsql timestamp-switch mismatch. The design-time factory now sets the same switch as runtime; the previously unapplied application baseline and review SQL were regenerated. This check validates the actual runtime model rather than relying solely on design-time drift checks.
- Merchant credentials and live public HTTPS callback/webhook delivery were not supplied or exercised. Production payment settlement, remote authenticated MCP, OAuth activation and production readiness are **not verified**. Existing production OAuth acceptance guards were preserved.
- The separate main continuation prompt is outside this repair acceptance; no unspecified stage requirements are claimed complete.

## Files

[Complete modified, added and removed file manifest](TOBE-FINAL-REPAIR-FILES.txt). Production configuration change: C:/fallahi/tobe-prod/docker/nginx/conf.d/production.conf (template only).
