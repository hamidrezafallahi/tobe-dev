# B-MCP-06 — Teacher Capabilities (candidate)
Base master 81e7490dfeeb0c8883bcc2eec0a7c2bb4cba7776. PR #25 merged externally; runs 49104538591 and 49104538604 succeeded.

## Contract
Opt-in AgentInterface:TeacherPortalEnabled (false by default). Only /mcp/user, primary Teacher role, exact token scope, current session/client/grant/resource validation on every invocation. Teacher identity is server-derived. No teacherId argument. Scope vocabulary:
- user.profile.read: get_my_profile (teacher role; name/role only)
- teacher.classes.read: list_my_teaching_classes, list_my_class_roster (active students), list_my_teaching_schedule, list_my_teaching_live_sessions (teacher-hosted sessions in assigned classes)
- teacher.attendance.read: list_my_class_attendance (active roster with marked/unmarked status)
- teacher.assignments.read: list_my_class_assignments, list_my_assignment_submissions (non-draft summaries)
- NEW teacher.gradebook.read: list_my_class_gradebook (explicit OAuth consent and client scope provisioning; authoritative existing gradebook calculation).
Class assignment is checked in application queries and related-resource predicates, not trusted from a caller. Unknown and unassigned resource IDs return not_found. Cursor pages 1–20; gradebook uses the existing per-class computation then pages its rows by student reference. No public/workload tools added. Existing student tools unchanged apart from shared actor resolver. No emails, phone numbers, staff notes, submission contents, files, URLs, participant records, room tokens or credentials. Student names/references and grades are limited to assigned teaching context. Treat text as untrusted.

## Non-goals
No create/update/delete, attendance marking, grading, live-session control, recording/file access, certificate issuance, enrollment/payment or admin permissions. Teacher-authorized writes need separate exact action and approval/idempotency boundaries; not implemented here. Existing REST remains authoritative. No migration or production activation. Prior real HTTPS/browser ingress acceptance and grant pagination remain outstanding.

## Tests
Focused real database fixture with two teachers, different classes and three students, foreign-ID denial, draft exclusion, pagination, gradebook parity and no mutations. Delegated OAuth SDK fixture adds teacher scope inventory and live own/foreign class calls. Existing workflow unchanged except focused test selection; consent label triggers T06. CI result pending.
