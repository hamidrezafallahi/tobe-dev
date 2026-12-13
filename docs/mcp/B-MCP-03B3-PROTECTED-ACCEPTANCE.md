# B-MCP-03B.3 — Protected Authentication Acceptance (candidate, not accepted)

Base master: 6753e850e0a55b34761764a0854fdbf66b9c8d4f (merged PR #21).
Prior PR HEAD: 0e03a66fcd0f14ed256646ec36d0fa34a8248dc7.
Prior CI: 49099404835 (B-MCP public foundation), 49099404876 (T06 identity frontend), both success.
Independent PR #22 PC-06A is out of scope. Luca reference remains the previously recorded reference.

## Candidate changes
- Dedicated GET/POST /api/mcp-identity/consent-grants, existing HTTPS issuer, rate/payload guard, server-only bridge, website JWT and live session; no agent token or caller-supplied subject accepted.
- Bounded listing (100 stored candidates, explicit truncation; full pagination pending) of owned delegated grants. Entries may include grants whose original session no longer permits access.
- Single grant revocation checks server-derived subject, delegated client type and scope, and persisted grant ownership. Revokes authorization and its tokens; no service-client grant management or school database access.
- Existing /auth/agent-consent without query is grant-management page. POST uses same-origin check, cookie-bound operation-specific signed ticket, exact grant ID and expiry. Generic BFF remains blocked.
- Focused real PostgreSQL integration test extends existing delegated code flow: no bridge, wrong token kind, foreign grant exclusion and revocation denial, own revocation, repeated revoke, revoked token denial, session invalidation. Existing CI filters already include this suite and frontend build.

Commits: a2e4bc99bf0b6cb8db605386057c5103fffc873f (API), 135e541dbb58bddecadcf1089fa6b252f4313910 (issuer guard), b7432b48fe3b6bea267c32544c75aa6f877f4596 (frontend), 22a54e61a1b6b089a467c2f65d590c3a24f17d61 (integration test).

Additional commits: be43364d567f326b992169be5da92fff7ccd3485 (isolated SQL-only replay migration), c368e98b1a7b498a584600ddd67f7eee44c64af5 (atomic replay gate), b60c0466f0f30e6829af102e1c95236d796adfe6 (frontend bridge), c704a74874130e045e7e77a74c56abe82a79f8be (replay regressions).

## Acceptance gates still open
- New candidate CI results not yet verified.
- Durable single-use consent ticket candidate is implemented; verify PostgreSQL migration, concurrent duplicate, denied replay and expired ticket tests in CI. The trusted frontend forwards its verified cookie-bound HMAC and expiry; the issuer consumes SHA-256(ticket) via a unique atomic insert before either decision. Fail closed if storage or code issuance fails; expired entries are pruned with a bounded SQL delete. No school schema change.
- Real HTTPS ingress and browser/Next.js end-to-end consent and grant revocation; verify wrong origin, forged ticket, expiry, altered callback and bridge header isolation. Do not use production or real student records.
- Full grant pagination and targeted review of concurrency/revocation reconciliation.
- Verify protected discovery is empty and cross-resource access denied. No protected business tools until identity acceptance.
- No production enablement, image publishing or merge. Preserve public and REST functionality.

Next: finish the open gates in this branch and obtain both CI successes plus browser/ingress evidence before B-MCP-04. B-MCP-02D completion must be verified against actual public catalog tooling, not inferred from roadmap text.
