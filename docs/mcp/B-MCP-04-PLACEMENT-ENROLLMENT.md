# B-MCP-04 — Placement & Enrollment candidate

Base master b88ff907d4e598da3e4a3df5d9ad4c8e2bbba9bb, PR #23 merged externally.
Previous exact HEAD 5b67f3f13c8cad0b58bd0e6f6b11dcce20e547bc: CI 49100543491 (T06), 49100543528 (B-MCP), 49100543493 (T02.1-R), all success. Browser/real HTTPS ingress and full grant pagination are still open from 03B.3; no production enablement. PR #22 PC-06A is independent. Verified B-MCP-02D tools list_programs/list_program_classes exist on master.

## Actual authorization and workflow
- Existing public program class catalog is the source of indicative tuition and availability, not an enrollment guarantee. The public placement-request form supports selected classId and revalidates the selection.
- PlacementController requires human authentication for published test list, test questions and submission. No test questions or answers are exposed to agents; no agent completes a test.
- ClassesController enroll and join waitlist are Director/Staff/Developer only. Do not grant students these operations via MCP. Existing WaitlistController accept/cancel requires owner or applicable staff authorization; accepting creates an enrollment. Neither is exposed as MCP write in this slice.
- GetMyWaitlistQuery has side effects (expiry processing/notifications), hence a separate bounded snapshot projection in Application, not a call to a mutating REST query. Stored status and calculated expiry are explicitly distinguished.

## Tool inventory (all read-only; opt-in AgentInterface:PlacementEnrollmentEnabled, default false)
Public /mcp: get_placement_request_handoff; preview_enrollment(programId,classId) — canonical exact class, indicative tuition/seats, official human form URL, seatReserved=false/paymentCreated=false.
Delegated /mcp/user, Student role and existing scope student.placement.read: list_placement_options, list_my_placement_attempts.
Delegated /mcp/user, Student role and existing scope student.classes.read: list_my_enrollments, list_my_waitlist.
No public or workload access to personal tools. Per-request discovery scope and per-call explicit OpenIddict authentication, current grant/session/role and exact audience. No user ID argument. Existing consent scopes unchanged. Pages 1–20 by ascending ID. No emails, names, notes, answer keys or roster. Use existing Application/MediatR, no direct data access in tools.

## Remaining
- Verify new focused CI and actual client/ingress acceptance before enabling any protected business tooling outside isolated Development/Staging.
- Human placement request handoff is not a recorded placement request or a formal registration. Existing staff processing and student's actual website acceptance remain the supported execution. No new public registration/payment API or duplicate business commands.
- Future write slice only after independent exact-action human confirmation, idempotency, concurrency, receipt/reconciliation and owner/staff scope design. Do not bypass existing staff-only workflow. No anonymous status lookup for contact-only placement requests without ownership proof.
- No schema migration, merge, production enablement, Docker publishing or deploy.
