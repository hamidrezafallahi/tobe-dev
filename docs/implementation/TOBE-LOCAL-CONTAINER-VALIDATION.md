# Isolated local container validation

Log location after repository cleanup: `.artifacts/repair-logs/` for the historical logs listed below. New content-authoring/OAuth acceptance: `.artifacts/mcp-authoring-postgres-tests.log` (16 passed, 0 failed/skipped); its separate disposable PostgreSQL container was removed after testing.

Passed: PostgreSQL 16 fresh migration and startup seeding; repeat startup; class-planning advisory-lock concurrency; model snapshot match; idempotent SQL replay; nginx -t for both workspace templates.

Evidence logs in development workspace: isolated-postgres-baseline.log, isolated-postgres-planning.log, isolated-model-check.log, isolated-sql-replay.log, isolated-nginx-tobe-dev.log, isolated-nginx-tobe-prod.log. API build passed. No full test suite was rerun for the design-time timestamp configuration correction.

Disposable PostgreSQL container removed; nginx check containers used --rm and --network none. Temporary TLS keys removed. Docker Desktop remains running as requested. No deployment, production connection, production database or real merchant payment was used.

Remaining Kartik blockers: merchant live API key and webhook signing secret; merchant readiness (receiving card, SMS-confirming device and sufficient fee wallet as applicable); stable encrypted-settings key storage; configured public HTTPS SiteUrl and real callback/webhook delivery; live server-verified payment/reconciliation acceptance. Official specification is available at https://kartik.club/docs; API documentation is not blocked.

Remaining MCP blockers: McpOAuthHosting explicitly limits workload OAuth to Development/Staging, so production protected OAuth cannot be enabled by flags. Separate identity database, exact HTTPS issuer/origin, signing and encryption certificates, approved OAuth clients/scopes/grants, trusted proxy addresses and independently authenticated remote acceptance have not been provisioned/verified in this session. Existing official SDK and local protocol/Studio regression acceptance remain validated by the prior focused tests. Nginx syntax now passes; deployed ingress, public DNS/TLS and production OAuth acceptance remain unverified. No guard was bypassed.
