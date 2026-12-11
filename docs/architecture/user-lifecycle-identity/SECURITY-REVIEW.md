# T01 static security review and user dependency inventory
Not independent T07 review. Source findings only; no exploit, runtime, CI or production tests. Priority describes impact if code paths behave as inspected, not measured exploitation.

| ID | Priority | Finding / evidence | Remediation |
|---|---|---|---|
| UL-01 | High | RefreshTokenCommandHandler checks token IsUsable only, not user.IsActive; JWT bearer in Program has no OnTokenValidated account/version check. | T04 state/version/session + rotation/revoke. |
| UL-02 | High | UpdateUserCommandHandler/ChangePasswordCommandHandler and DeleteUserCommandHandler do not invalidate tokens on password/role/state change; BFF logout only cookies. | T03/T04 atomic revocation and real logout. |
| UL-03 | High | UserRoleGuard only queries role; no IsActive check; current role guard permits Director managing Director, no self/last-director check on delete/deactivate/demotion. | T03/T05 explicit actor/target guard, serialized invariant across all writers. |
| UL-04 | High | 8 Cascade and 1 SetNull direct User FKs include learning history and teacher assignment. Generic repository Remove physically deletes. | T05 protected references + DB constraints before enabling hard delete. |
| UL-05 | High | Phone trim only; no unique index/ownership; email-only login. Existing SMS sender not verification. | T02 normalization & unique; T04 actual verification or phone-login disabled. |
| UL-06 | High | Raw RefreshToken.Token and ReplacedByToken, read/rotate/save without demonstrated atomic concurrency guard; BFF 30s in-process cache. | T04 digest + session/family atomic rotation, concurrent tests. |
| UL-07 | Medium | Email prechecks use filtered Users; deleted identifiers hidden while unique DB index still reserves. Create/register precheck failure status differs from DB conflict; Excel catches any unique conflict as Email. | T02/T03 unfiltered existence + index-specific mapping. Public registration avoid enumeration. |
| UL-08 | High | Audit writer saves after business commit and catches exceptions; update audits role change only, delete no audit. | T03/T05 transactional mandatory audit and redacted metadata. |
| UL-09 | Medium | Login skips password hash for unknown account, distinct inactive response after valid password; IP-only rate limiter. | T04 uniform public response and comparable work, account+IP limits. |
| UL-10 | High | Global !IsDeleted filter + required navigations can hide historical rows; soft-delete does not change IsActive, no restore. | T05 targeted history projections, state transitions and restore tests. |
| UL-11 | Medium | BFF revalidate role uses jwtDecode only; limited to public cache revalidation but not trusted authorization. SignalR/LiveKit/session revocation coverage unresolved. | T04 trusted check and hub/media design; test. |
| UL-12 | Medium | GET user directory/by-ID/export allowed to Staff; query handlers do not scope to manageable target roles. Existing full-directory export test. | Clarify read vs manage policy and selector needs; minimize access with explicit acceptance and regression tests. |
| UL-13 | High | DatabaseInitializer catches migration failure and falls back to EnsureCreated; email-based seeding may recreate changed seed accounts. master push deployment workflow lacks isolated PR test gate. | T02 fail-closed migration and seed policy; T08 non-deploying CI, no master writes. |

## Direct foreign keys: pinned EF model snapshot
35 direct FKs to User extracted from HasOne(User) entries in BackEnd/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs (source model, not live catalog). 26 Restrict / 8 Cascade / 1 SetNull. All protected by default except expressly approved ephemeral session/preferences cleanup. Exact table/constraint names and additional migrations must be checked against PostgreSQL catalog on isolated DB. Check soft-deleted child rows too.

| Existing action | Dependent entity.property | Proposed hard-delete policy |
|---|---|---|
| Restrict | Article.AuthorId | Block |
| Restrict | AssignmentSubmission.GradedByUserId | Block |
| Restrict | AssignmentSubmission.StudentUserId | Block |
| Restrict | AttendanceRecord.StudentUserId | Block |
| Restrict | AuditLog.ActorUserId | Block |
| Restrict | Certificate.IssuedByUserId | Block |
| Restrict | ChatMessage.UserId | Block |
| Restrict | ClassAnnouncement.AuthorUserId | Block |
| Restrict | ClassAssignment.CreatedByTeacherUserId | Block |
| Restrict | ClassEnrollment.StudentUserId | Block |
| Restrict | ClassQuiz.CreatedByTeacherUserId | Block |
| SetNull | CourseClass.TeacherUserId | Block; no silent unassignment |
| Cascade | EmailNotificationLog.UserId | Block pending retention policy |
| Cascade | InAppNotification.UserId | Block pending retention policy |
| Restrict | Invoice.StudentUserId | Block |
| Restrict | LibraryItem.UploadedByUserId | Block |
| Restrict | LiveSession.TeacherUserId | Block |
| Restrict | LiveSessionParticipant.UserId | Block |
| Cascade | ModuleItemCompletion.UserId | Block; educational progress |
| Restrict | NotificationBroadcast.AuthorUserId | Block |
| Cascade | NotificationPreference.UserId | Candidate ephemeral cleanup |
| Restrict | PaymentRecord.ReceivedByUserId | Block |
| Restrict | PlacementAttempt.UserId | Block |
| Restrict | QuestionBankItem.CreatedByUserId | Block |
| Restrict | QuizAttempt.StudentUserId | Block |
| Cascade | RefreshToken.UserId | Revoke/cleanup atomically |
| Restrict | Review.AuthorUserId | Block |
| Restrict | Review.TeacherUserId | Block |
| Restrict | SessionFeedback.UserId | Block |
| Cascade | StudentGrammarLesson.UserId | Block; learning history |
| Cascade | StudentWord.UserId | Block; learning history |
| Restrict | SurveySubmission.StudentId | Block |
| Restrict | TeacherProfile.UserId | Block |
| Restrict | WaitlistEntry.StudentUserId | Block |
| Cascade | WebPushSubscription.UserId | Candidate ephemeral cleanup |

Non-FK candidate references from snapshot: AttendanceRecord.MarkedByUserId, Review.ModeratedByUserId, SessionGrammarItem.PinnedByUserId, SessionVocabularyItem.PinnedByUserId, SessionRecording.StartedByUserId, NotificationBroadcast.TargetId (polymorphic; verify target type). BaseEntity.CreatedBy/UpdatedBy/DeletedBy across tables are scalar actor IDs. AuditLog.EntityType/EntityId also polymorphic; preserve historical target ID even after deletion (not blanket FK). Check additional scalar properties (including changed/voided/issued actors with different names), JSON, files, background jobs, downstream relations (invoices, enrollment, payments, certificates, survey answers, notification delivery) and runtime media. Snapshot extraction is not an exhaustive semantic dependency scan. Any unidentified dependency or mismatch blocks Hard Delete. Before enabling, verify no protected record can be cascade-deleted/nullified even with concurrent inserts; FK Restrict or verified transactional DB enforcement. Never rely on precheck alone.

## Verification and release gates
Review current auth/rate-limit, role assignment, audit and import tests; add tests for old token/session, inactive refresh, password reset/demotion, current/last Director concurrency, race duplicate registration/edit, unknown public identifiers, disabled verification, replay/expiry/attempt exhaustion, guest fence, history after soft-delete, hard-delete dependency cases including all cascade/set-null edges and hidden rows, audit failure rollback, PostgreSQL migration/rollback, frontend BFF and hubs/LiveKit. Existing SQLite tests alone insufficient. No tests executed T01. T07 independent reviewer required.
