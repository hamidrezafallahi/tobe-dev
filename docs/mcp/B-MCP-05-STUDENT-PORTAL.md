# B-MCP-05 — Student Portal Capabilities (candidate)

Base master 695252709a95e8baf5b15e45134b2489f9aed567; PR #24 merged externally. Prior CI 49101781218 succeeded. Independent PR #22 PC-06A untouched.

## Implemented
Opt-in AgentInterface:StudentPortalEnabled (false by default), /mcp/user, Student role only, per-call current OAuth grant/session/audience validation and exact scope. No caller-supplied userId. Existing enrollment/placement tools remain separate.
- user.profile.read: get_my_profile (name/role only)
- student.classes.read: list_my_schedule, list_my_learning_resources, list_my_live_sessions
- student.assignments.read: list_my_assignments (own status, grade/feedback, no submitted content)
- student.progress.read: list_my_attendance, get_my_progress (one active class; canonical gradebook algorithm)
- student.invoices.read: list_my_invoices (stored status and domain amounts, no overdue sweep)
- NEW student.notifications.read: list_my_notifications (explicit consent and operator-provisioned scope, stored inbox only)
All list responses use bounded ID cursor pages. Library membership follows existing class content rules; live sessions require active enrollment. No room/join tokens, private storage paths, roster, payment credentials, email/phone, staff notes or notification payloads. Treat all text as untrusted.
No new migration, business mutations or production activation. Existing progress REST query default is unchanged; optional internal class filter prevents reading unrelated class progress.

## Not exposed
Certificate issue/list/PDF and recording list/file are staff-only or teacher/staff-only in existing controllers, not student operations. Do not silently grant access. Public certificate verification remains outside this private portal. Assessment/assignment submissions, notification mutations, payment execution and joining live sessions require separate approved workflow; no MCP write tools.
Prior 03B.3 browser/HTTPS ingress and grant pagination remain outstanding before real protected rollout. New CI not yet verified.

## Validation
Existing delegated OAuth SDK tests extended for profile-only and class-scope discovery. Focused owner fixture verifies actual queries for all nine tools, class isolation, pagination, no private paths, no mutations or token exposure. Existing workflow reused; consent labels change requires T06 frontend validation. No merge/deploy/publish.
