# TIV2 final security and release review
Baseline: 713197c17e022f21292c15317b22f5810451b9ec. Both identity CI runs successful (48983119988, 48983120085), including isolated PostgreSQL, focused contracts, advisory gate, backend image build (no push) and frontend production build. These checks do not prove production data readiness.

## Findings and disposition
- HIGH — Unverified public registration can reserve another person's national code or email. A checksum is not ownership evidence. Default-deny anonymous registration via Identity:AllowUnverifiedPublicRegistration; UI obtains server status and fails closed. Explicit opt-in is possible only after owner risk decision; recommended reception approval or authoritative identity verification before activation/reservation. Administrative creation is unaffected. No deployment configuration changed.
- HIGH — Historical VerifiedIdentityStorage migration requires canonical unique legacy contacts before TIV2 relaxes phone uniqueness. Dirty data must be reviewed; never auto-delete, merge accounts or silently normalize conflicting identities. Added actual populated synthetic upgrade/rollback test, dirty-data rejection check, and explicit refusal of downgrade once each new identity/contact feature has data. A read-only operator preflight on the real deployment target remains required.
- Credential privacy — No national ID/username claims or directory export; private staff role-scoped endpoint; no raw credential request errors in Next auth logs. Username corrections revoke sessions and audit event without value.
- Shared-phone login — fail closed when multiple nondeleted accounts match, including inactive accounts; canonical normalization and account-level attempt budgets. A number interpreted as both username and another account's phone is rejected. Legacy email login remains.
- Residual — login attempts are per process; table-level write lock serializes identity operations. Assess throughput and multi-replica rate-limit policy before scaling.
- CI scope — expanded regression to account-creation fixture classes changed by strict contract, without repeating unrelated suites. Latest CI pending.
- No production access, deployment, merge or real identity data reviewed. Do not mark full release approved until fresh CI, operator preflight, backup/restore and public-registration policy are accepted. If deploying with public registration disabled, communicate reception-only account creation.

## Operator checklist (not executed)
1. Confirm deployment commit, current migration history and schema; take encrypted backup, test restore in isolated environment.
2. Run read-only identity preflight with least-privilege credentials; obtain only aggregate results. Resolve canonical/duplicate conflicts under owner-approved identity decisions, no automatic changes.
3. Rehearse exact migrations on restored staging copy; compare IDs, enrollments, invoices, session ownership and role/state counts. Validate login, staff edit and restore, shared contact and optional email.
4. Keep public self-registration off until verification/approval or explicit risk acceptance. Ensure HTTPS and access controls, monitor migration failures and authentication rate limits. Rollback guards deliberately refuse destructive downgrade after new identity data.
