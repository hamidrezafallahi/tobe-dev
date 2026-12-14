import type { MessageKey } from "@lib/i18n/messages";

export const CEFR_LEVELS = [
  "Pre-A1",
  "A1",
  "A1+",
  "A2",
  "A2+",
  "B1",
  "B1+",
  "B2",
  "B2+",
  "C1",
  "C2",
] as const;

export type CefrLevel = (typeof CEFR_LEVELS)[number];

export type UserRole =
  | "Director"
  | "Staff"
  | "Developer"
  | "Teacher"
  | "Student"
  | "Guest";

export interface TokenPayload {
  sub?: string;
  unique_name?: string;
  name?: string;
  email?: string | string[];
  role?: UserRole | UserRole[];
  exp?: number;
}

export interface ApiResponse<T = unknown> {
  isSuccess: boolean;
  error?: string;
  message?: string;
  data?: T;
}

export interface AuthUser {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
}

export interface ClassItem {
  id: string;
  title: string;
  level?: string;
  teacherUserId?: number | null;
  teacherName?: string;
  studentCount?: number;
  enrollmentCount?: number;
  capacity?: number;
  isLive?: boolean;
  sessionId?: string;
  termName?: string;
  termId?: number;
  courseId?: number;
  courseName?: string;
  isActive?: boolean;
}

export interface ClassModuleItem {
  id: number;
  classId: number;
  title: string;
  sortOrder: number;
  isPublished: boolean;
}

export type ModuleContentType = "Library" | "Grammar" | "ExternalLink" | 0 | 1 | 2;

export interface ClassModuleContentItem {
  id: number;
  moduleId: number;
  classId: number;
  contentType: ModuleContentType;
  sortOrder: number;
  title: string;
  slug?: string | null;
  filePath?: string | null;
  mediaType?: string | null;
  isPublished?: boolean | null;
  externalUrl?: string | null;
  /** Student ticked this item as done (learning path only). */
  isCompleted?: boolean;
}

export function isModuleGrammar(contentType: ModuleContentType): boolean {
  return contentType === "Grammar" || contentType === 1;
}

export function isModuleLibrary(contentType: ModuleContentType): boolean {
  return contentType === "Library" || contentType === 0;
}

export function isModuleExternal(contentType: ModuleContentType): boolean {
  return contentType === "ExternalLink" || contentType === 2;
}

export interface ClassLearningPathModule {
  id: number;
  classId: number;
  title: string;
  sortOrder: number;
  isPublished: boolean;
  items: ClassModuleContentItem[];
}

export interface GrammarLessonApi {
  languageId?: number;
  id: number;
  title: string;
  slug: string;
  summary?: string;
  level?: string;
  isPublished?: boolean;
}

export interface LibraryItemApi {
  id: number;
  title: string;
  description?: string | null;
  mediaType: string;
  filePath: string;
  mimeType?: string;
}

export type SubmissionType = "File" | "Text" | "Link" | "Mixed" | 0 | 1 | 2 | 3;

export interface ClassAssignmentItem {
  id: number;
  classId: number;
  moduleId?: number | null;
  title: string;
  instructions?: string | null;
  dueAtUtc: string;
  maxScore: number;
  allowLate: boolean;
  submissionType: SubmissionType;
  createdByTeacherUserId: number;
  createdByTeacherName: string;
  /** Teacher/staff only: hand-ins that are not drafts. */
  submittedCount?: number | null;
  /** Teacher/staff only: submitted but not graded yet. */
  ungradedCount?: number | null;
  studentCount?: number | null;
}

/** Label key of a submission type (models.submissionType.*). */
export function submissionTypeKey(type: SubmissionType): MessageKey {
  if (type === "Text" || type === 1) return "models.submissionType.Text";
  if (type === "Link" || type === 2) return "models.submissionType.Link";
  if (type === "Mixed" || type === 3) return "models.submissionType.Mixed";
  return "models.submissionType.File";
}

export function isTextSubmissionType(type?: SubmissionType | null): boolean {
  return type === "Text" || type === 1;
}

export type QuizQuestionType = "MultipleChoice" | "TrueFalse" | 0 | 1;

export interface QuizChoiceItem {
  id: number;
  text: string;
  sortOrder: number;
}

export interface QuizQuestionItem {
  id: number;
  prompt: string;
  type: QuizQuestionType;
  sortOrder: number;
  bankItemId?: number | null;
  choices: QuizChoiceItem[];
}

export interface QuestionBankChoiceItem {
  id: number;
  text: string;
  sortOrder: number;
  isCorrect: boolean;
}

export interface QuestionBankItem {
  id: number;
  prompt: string;
  type: QuizQuestionType;
  levelCode: string;
  createdByUserId: number;
  choices: QuestionBankChoiceItem[];
}

export interface ClassQuizSummary {
  id: number;
  classId: number;
  title: string;
  maxScore: number;
  isPublished: boolean;
  questionCount: number;
  /** Teacher/staff only. */
  attemptCount?: number | null;
  averagePercent?: number | null;
}

export interface ClassQuizDetail {
  id: number;
  classId: number;
  title: string;
  maxScore: number;
  isPublished: boolean;
  questions: QuizQuestionItem[];
}

export interface QuizAttemptItem {
  id: number;
  quizId: number;
  quizTitle: string;
  startedAt: string;
  completedAt?: string | null;
  score?: number | null;
  correctCount?: number | null;
  totalQuestions?: number | null;
  maxScore?: number | null;
}

export interface MyQuizAttempt {
  exists: boolean;
  attempt?: QuizAttemptItem | null;
}

export function isTrueFalseType(type: QuizQuestionType): boolean {
  return type === "TrueFalse" || type === 1;
}

export type SubmissionStatus = "Draft" | "Submitted" | "Returned" | "Resubmitted" | 0 | 1 | 2 | 3;

export interface AssignmentSubmissionItem {
  id: number;
  assignmentId: number;
  studentUserId: number;
  studentName?: string;
  status: SubmissionStatus;
  submittedAt?: string | null;
  isLate: boolean;
  bodyText?: string | null;
  filePath?: string | null;
  originalFileName?: string | null;
  linkUrl?: string | null;
  score?: number | null;
  feedback?: string | null;
  gradedByUserId?: number | null;
  gradedByName?: string | null;
  gradedAt?: string | null;
  rubricContent?: number | null;
  rubricOrganization?: number | null;
  rubricLanguage?: number | null;
}

export interface MyAssignmentSubmission {
  exists: boolean;
  submission?: AssignmentSubmissionItem | null;
}

/** Label key of a submission status (models.submissionStatus.*). */
export function submissionStatusKey(status: SubmissionStatus): MessageKey {
  if (status === "Submitted" || status === 1) return "models.submissionStatus.Submitted";
  if (status === "Returned" || status === 2) return "models.submissionStatus.Returned";
  if (status === "Resubmitted" || status === 3) return "models.submissionStatus.Resubmitted";
  return "models.submissionStatus.Draft";
}

export function isDraftStatus(status: SubmissionStatus): boolean {
  return status === "Draft" || status === 0;
}

export interface HomeworkInboxItem {
  id: number;
  classId: number;
  classTitle: string;
  title: string;
  dueAtUtc: string;
  maxScore: number;
  allowLate: boolean;
  submissionType: SubmissionType;
  submissionStatus?: SubmissionStatus | null;
  score?: number | null;
}

export interface HomeworkInbox {
  open: HomeworkInboxItem[];
  past: HomeworkInboxItem[];
}

export function isSubmittedStatus(status: SubmissionStatus): boolean {
  return status === "Submitted" || status === 1;
}

export function isReturnedStatus(status: SubmissionStatus): boolean {
  return status === "Returned" || status === 2;
}

function wantsText(type: SubmissionType): boolean {
  return type === "Text" || type === 1 || type === "Mixed" || type === 3;
}

function wantsFile(type: SubmissionType): boolean {
  return type === "File" || type === 0 || type === "Mixed" || type === 3;
}

function wantsLink(type: SubmissionType): boolean {
  return type === "Link" || type === 2 || type === "Mixed" || type === 3;
}

export const assignmentSubmissionFields = { wantsText, wantsFile, wantsLink };

export type EnrollmentStatus =
  | "PendingPayment"
  | "Active"
  | "Suspended"
  | "Dropped"
  | "Completed"
  | "TransferredOut";

export interface EnrollmentItem {
  id: number;
  classId: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  status: EnrollmentStatus | string;
  enrolledAt: string;
  activatedAt?: string | null;
  droppedAt?: string | null;
  notes?: string | null;
}

export interface EnrollmentTransferResult {
  fromEnrollment: EnrollmentItem;
  toEnrollment: EnrollmentItem;
}

export const ENROLLMENT_STATUSES: EnrollmentStatus[] = [
  "PendingPayment",
  "Active",
  "Suspended",
  "Dropped",
  "Completed",
  "TransferredOut",
];

export const ENROLLMENT_STATUS_KEYS: Record<EnrollmentStatus, MessageKey> = {
  PendingPayment: "models.enrollment.PendingPayment",
  Active: "models.enrollment.Active",
  Suspended: "models.enrollment.Suspended",
  Dropped: "models.enrollment.Dropped",
  Completed: "models.enrollment.Completed",
  TransferredOut: "models.enrollment.TransferredOut",
};

export interface ScheduleItem {
  id: string;
  classId: string;
  classTitle: string;
  teacherName: string;
  startAt: string;
  endAt: string;
  room?: string;
}

export type OccurrenceStatus =
  | "Scheduled"
  | "Live"
  | "Completed"
  | "Cancelled";

export type AttendanceStatus = "Present" | "Late" | "Absent" | "Excused";

export const ATTENDANCE_STATUSES: AttendanceStatus[] = [
  "Present",
  "Late",
  "Absent",
  "Excused",
];

export const ATTENDANCE_STATUS_KEYS: Record<AttendanceStatus, MessageKey> = {
  Present: "models.attendance.Present",
  Late: "models.attendance.Late",
  Absent: "models.attendance.Absent",
  Excused: "models.attendance.Excused",
};

export interface AttendanceRosterRow {
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  attendanceId?: number | null;
  status?: AttendanceStatus | string | null;
  source?: string | null;
  markedByUserId?: number | null;
  markedAt?: string | null;
  note?: string | null;
}

export interface OccurrenceAttendanceRoster {
  occurrenceId: number;
  classId: number;
  classTitle?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  rows: AttendanceRosterRow[];
}

export interface AttendanceSuggestionRow {
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  suggestedStatus: AttendanceStatus | string;
  presentSeconds: number;
  thresholdSeconds: number;
  everJoined: boolean;
  willApply: boolean;
  skipReason?: string | null;
  existingStatus?: string | null;
  existingSource?: string | null;
}

export interface AttendanceSuggestions {
  occurrenceId: number;
  classId: number;
  liveSessionId?: number | null;
  liveStartedAt?: string | null;
  liveEndedAt?: string | null;
  sessionDurationSeconds: number;
  rows: AttendanceSuggestionRow[];
}

export interface ClassAttendanceReportRow {
  occurrenceId: number;
  startsAtUtc: string;
  endsAtUtc: string;
  sequenceNo: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  status?: AttendanceStatus | string | null;
  source?: string | null;
  markedAt?: string | null;
  note?: string | null;
}

export interface ClassAttendanceReport {
  classId: number;
  classTitle: string;
  fromUtc?: string | null;
  toUtc?: string | null;
  occurrenceCount: number;
  studentCount: number;
  rows: ClassAttendanceReportRow[];
}

export interface CertificateEligibilityItem {
  enrollmentId: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  enrollmentStatus: string;
  attendancePercent: number;
  presentOrExcusedCount: number;
  occurrenceCount: number;
  requiredAttendancePercent: number;
  eligible: boolean;
  certificateId?: number | null;
  serialNumber?: string | null;
}

export interface CertificateItem {
  id: number;
  enrollmentId: number;
  type: string;
  issuedAt: string;
  serialNumber: string;
  payloadHash: string;
  pdfPath: string;
  attendancePercent: number;
  requiredAttendancePercent: number;
  presentOrExcusedCount: number;
  occurrenceCount: number;
  finalPercent?: number | null;
  requiredFinalPercent?: number | null;
  studentName: string;
  classTitle: string;
  issuedByUserId: number;
}

export interface CompletionEligibilityItem {
  enrollmentId: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  enrollmentStatus: string;
  attendancePercent: number;
  presentOrExcusedCount: number;
  occurrenceCount: number;
  requiredAttendancePercent: number;
  finalPercent: number;
  requiredFinalPercent: number;
  homeworkPercent?: number | null;
  quizPercent?: number | null;
  eligible: boolean;
  enrollmentCompleted: boolean;
  attendanceMet: boolean;
  finalGradeMet: boolean;
  certificateId?: number | null;
  serialNumber?: string | null;
}

export interface CertificatePublicVerify {
  valid: boolean;
  serialNumber: string;
  type: string;
  studentName: string;
  classTitle: string;
  issuedAt: string;
  attendancePercent: number;
  finalPercent?: number | null;
  payloadFingerprint: string;
  hashMatches?: boolean | null;
}

export interface GradebookWeights {
  attendancePercent: number;
  homeworkPercent: number;
  quizzesPercent: number;
  source?: string;
}

export interface GradebookRow {
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  attendancePercent?: number | null;
  homeworkPercent?: number | null;
  quizPercent?: number | null;
  finalPercent: number;
  presentOrExcusedCount: number;
  occurrenceCount: number;
  gradedAssignmentCount: number;
  assignmentCount: number;
  completedQuizCount: number;
  quizCount: number;
  enrollmentStatus: string;
}

export interface ClassGradebook {
  classId: number;
  classTitle: string;
  weights: GradebookWeights;
  rows: GradebookRow[];
}

export interface StudentProgress {
  classId: number;
  classTitle: string;
  level: string;
  attendancePercent?: number | null;
  presentOrExcusedCount: number;
  occurrenceCount: number;
  assignmentsCompleted: number;
  assignmentCount: number;
  homeworkPercent?: number | null;
  quizzesCompleted: number;
  quizCount: number;
  quizPercent?: number | null;
  finalPercent: number;
  weights: GradebookWeights;
}

export interface OccurrenceItem {
  id: number;
  classId: number;
  classTitle?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  sequenceNo: number;
  sourceScheduleId?: number | null;
  status: OccurrenceStatus | string;
  /** Kept after the class ends (history); use `isLive` to know whether the room is open now. */
  liveSessionId?: number | null;
  titleOverride?: string | null;
  isMakeup: boolean;
  /** The room for this occurrence is open right now (false once the teacher ends it or its time is over). */
  isLive?: boolean;
  deliveryMode?: string;
  /** In-person only: the room noted on the weekly slot. */
  place?: string | null;
}

export interface GrammarItem {
  id: string | number;
  slug: string;
  title: string;
  summary?: string;
  level?: string;
  pdfUrl?: string;
  pdfPath?: string | null;
  contentHtml?: string | null;
  contentMd?: string | null;
  isPublished?: boolean;
}

export interface LibraryItem {
  id: string;
  title: string;
  description?: string;
  mediaType: "pdf" | "audio" | "video" | "other";
  /** The file as uploaded (downloads, PDFs). */
  fileUrl: string;
  /** What audio/video players load: a copy that plays on every device once the server made one. */
  playUrl?: string;
  /** Unchecked / Converting while that copy is being made; Ready or Failed after. */
  playbackStatus?: string;
  requiresAuth?: boolean;
  /**
   * Class media only. "server": the media bot plays it into the LiveKit room and every browser shows that
   * stream (Media__SharedPlayback=server); "client" or absent: every browser loads the file itself.
   */
  delivery?: "client" | "server";
  /** Server delivery: length of the file in seconds, for the teacher's seek bar. */
  durationSec?: number;
  /** Server delivery: whether the stream carries a picture (false for an audio file). */
  hasVideo?: boolean;
}

export function libraryDownloadUrl(id: string | number): string {
  return `/auth/bff/Library/${encodeURIComponent(String(id))}/download`;
}

/** Player source; the status in the query makes players load again once the playable copy is ready. */
export function libraryPlayUrl(id: string | number, playbackStatus?: string): string {
  return `/auth/bff/Library/${encodeURIComponent(String(id))}/play${playbackStatus ? `?v=${encodeURIComponent(playbackStatus)}` : ""}`;
}

/** The server is still making a copy that plays on every device. */
export function isPreparingPlayback(item: Pick<LibraryItem, "mediaType" | "playbackStatus">): boolean {
  return (item.mediaType === "audio" || item.mediaType === "video") && (item.playbackStatus === "Unchecked" || item.playbackStatus === "Converting");
}

export function mapLibraryItem(item: LibraryItemApi | Record<string, unknown>): LibraryItem {
  const raw = item as Record<string, unknown>;
  const rawMediaType = raw.mediaType ?? raw.MediaType ?? "other";
  const mediaType =
    typeof rawMediaType === "number"
      ? ["pdf", "audio", "video", "other", "other"][rawMediaType] ?? "other"
      : String(rawMediaType).toLowerCase();
  const normalizedMediaType =
    mediaType === "pdf" || mediaType === "audio" || mediaType === "video"
      ? mediaType
      : "other";
  const id = String(raw.id ?? raw.Id ?? "");
  const playbackStatus = raw.playbackStatus ?? raw.PlaybackStatus;

  return {
    id,
    title: String(raw.title ?? raw.Title ?? "فایل کتابخانه"),
    description: typeof raw.description === "string" ? raw.description : undefined,
    mediaType: normalizedMediaType,
    fileUrl: libraryDownloadUrl(id),
    playUrl: libraryPlayUrl(id, typeof playbackStatus === "string" ? playbackStatus : undefined),
    playbackStatus: typeof playbackStatus === "string" ? playbackStatus : undefined,
    requiresAuth: true,
  };
}

export interface ChatMessage {
  id: string;
  userId: string;
  userName: string;
  text: string;
  sentAt: string;
  isHidden?: boolean;
}

export interface ParticipantMediaPermission {
  userId: string;
  canAudio: boolean;
  canVideo: boolean;
}

export interface PlacementChoiceItem {
  id: number;
  text: string;
  sortOrder: number;
}

export interface PlacementQuestionItem {
  id: number;
  prompt: string;
  sortOrder: number;
  choices: PlacementChoiceItem[];
}

export interface PlacementTestSummary {
  id: number;
  title: string;
  levelScale: string;
  isPublished: boolean;
  questionCount: number;
}

export interface PlacementTestDetail {
  id: number;
  title: string;
  levelScale: string;
  isPublished: boolean;
  questions: PlacementQuestionItem[];
}

export interface PlacementAttemptItem {
  id: number;
  testId: number;
  testTitle: string;
  startedAt: string;
  completedAt?: string | null;
  rawScore?: number | null;
  totalQuestions?: number | null;
  recommendedLevel?: string | null;
}

export interface PlacementClassSuggestion {
  classId: number;
  title: string;
  level: string;
  capacity: number;
  enrollmentCount: number;
  seatsRemaining: number;
  alreadyEnrolled: boolean;
  termClosed: boolean;
  programId?: number | null;
  programName?: string | null;
  termName?: string | null;
  deliveryMode?: string;
  format?: string;
}

export interface PlacementAdmission {
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  latestAttempt?: PlacementAttemptItem | null;
  suggestedClasses: PlacementClassSuggestion[];
}

export interface ClassAnnouncementItem {
  id: number;
  classId: number;
  classTitle: string;
  authorUserId: number;
  authorName: string;
  title: string;
  body: string;
  publishedAt: string;
}

export type NotificationCategory = "Classes" | "Homework" | "Billing" | "Enrollment" | "Admin";

export interface NotificationPreferenceItem {
  category: NotificationCategory;
  pushEnabled: boolean;
}

export type BroadcastAudience = "AllUsers" | "AllStudents" | "AllTeachers" | "AllStaff" | "Class" | "Course" | "Program";

export interface NotificationBroadcastItem {
  id: number;
  audience: BroadcastAudience;
  targetId?: number | null;
  targetName?: string | null;
  authorName: string;
  title: string;
  body: string;
  recipientCount: number;
  publishedAt: string;
}

export interface InAppNotificationItem {
  id: number;
  templateKey: string;
  title: string;
  body: string;
  payloadJson?: string | null;
  relatedEntityType: string;
  relatedEntityId: number;
  sentAt: string;
  readAt?: string | null;
  isRead: boolean;
}

export interface InAppNotificationSummary {
  items: InAppNotificationItem[];
  unreadCount: number;
}

export type WaitlistStatus =
  | "Waiting"
  | "Offered"
  | "Accepted"
  | "Expired"
  | "Cancelled";

export const WAITLIST_STATUS_KEYS: Record<WaitlistStatus, MessageKey> = {
  Waiting: "models.waitlist.Waiting",
  Offered: "models.waitlist.Offered",
  Accepted: "models.waitlist.Accepted",
  Expired: "models.waitlist.Expired",
  Cancelled: "models.waitlist.Cancelled",
};

export interface WaitlistEntryItem {
  id: number;
  classId: number;
  classTitle?: string | null;
  studentUserId: number;
  studentName?: string | null;
  studentEmail?: string | null;
  position: number;
  status: WaitlistStatus | string;
  queuedAt: string;
  offeredAt?: string | null;
  expiresAt?: string | null;
}

export type FeePlanScope = "Program" | "Course" | "Class";
export type FeePlanSource = "None" | "Class" | "ProgramTerm" | "Program" | "CourseTerm" | "Course";

export interface FeePlanItem {
  id: number;
  programId?: number | null;
  programName?: string | null;
  courseId?: number | null;
  courseName?: string | null;
  classId?: number | null;
  classTitle?: string | null;
  termId?: number | null;
  termName?: string | null;
  title: string;
  amount: number;
  currency: string;
  scope: FeePlanScope | string | "ArchivedCourse";
  archivedCourseId?: number | null;
}

export interface ResolvedFeePlan {
  classId: number;
  exists: boolean;
  feePlanId?: number | null;
  amount?: number | null;
  currency?: string | null;
  title?: string | null;
  source: FeePlanSource | string;
}

export type InvoiceStatus =
  | "Draft"
  | "Issued"
  | "PartiallyPaid"
  | "Paid"
  | "Void"
  | "Overdue";

export const INVOICE_STATUS_KEYS: Record<InvoiceStatus, MessageKey> = {
  Draft: "models.invoice.Draft",
  Issued: "models.invoice.Issued",
  PartiallyPaid: "models.invoice.PartiallyPaid",
  Paid: "models.invoice.Paid",
  Void: "models.invoice.Void",
  Overdue: "models.invoice.Overdue",
};

export interface InvoiceLineItem {
  id: number;
  description: string;
  quantity: number;
  unitAmount: number;
  lineTotal: number;
  sortOrder: number;
  feePlanId?: number | null;
}

export interface InvoiceItem {
  id: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  enrollmentId?: number | null;
  classId?: number | null;
  classTitle?: string | null;
  issueDate: string;
  dueDate: string;
  status: InvoiceStatus | string;
  totalAmount: number;
  discountAmount: number;
  netAmount: number;
  paidAmount?: number;
  remainingAmount?: number;
  currency: string;
  lineItems: InvoiceLineItem[];
  payments?: PaymentRecordItem[];
  discountChanges?: InvoiceDiscountChangeItem[];
  creditNotes?: CreditNoteItem[];
  voidChanges?: InvoiceVoidChangeItem[];
}

export type PaymentMethod = "Cash" | "Card" | "Transfer" | "OnlineGateway";

export const PAYMENT_METHOD_KEYS: Record<Exclude<PaymentMethod, "OnlineGateway">, MessageKey> = {
  Cash: "models.paymentMethod.Cash",
  Card: "models.paymentMethod.Card",
  Transfer: "models.paymentMethod.Transfer",
};

export interface PaymentRecordItem {
  id: number;
  invoiceId: number;
  amount: number;
  paidAt: string;
  method: PaymentMethod | string;
  referenceCode?: string | null;
  receivedByUserId: number;
  receivedByName: string;
}

export interface InvoiceDiscountChangeItem {
  id: number;
  fromAmount: number;
  toAmount: number;
  reason?: string | null;
  changedAt: string;
  changedByUserId?: number | null;
}

export interface CreditNoteItem {
  id: number;
  amount: number;
  reason: string;
  issuedAt: string;
  createdByUserId?: number | null;
}

export interface InvoiceVoidChangeItem {
  id: number;
  fromStatus: string;
  reason: string;
  creditNoteId?: number | null;
  changedAt: string;
  changedByUserId?: number | null;
}

export interface TermRevenueMethodBreakdown {
  method: string;
  amount: number;
  count: number;
}

export interface TermRevenueReport {
  termId: number;
  termName: string;
  termCode: string;
  fromDate: string;
  toDate: string;
  currency: string;
  paidTotal: number;
  paymentCount: number;
  creditNoteTotal: number;
  creditNoteCount: number;
  netTotal: number;
  byMethod: TermRevenueMethodBreakdown[];
  invoicedTotal?: number;
  invoiceCount?: number;
  outstandingTotal?: number;
  overdueTotal?: number;
  discountTotal?: number;
  discountCount?: number;
  /** Temporary legacy compatibility until PC-06. */
  byCourse?: Array<{ courseName: string; invoiced: number; collected: number; outstanding: number; invoiceCount: number }> | null;
  byProgram?: Array<{ programId: number | null; programName: string | null; invoiced: number; collected: number; outstanding: number; invoiceCount: number }> | null;
}

// ─── Public site: courses, teachers, reviews, placement requests ────────────

export const TEACHING_MODES = ["Online", "InPerson", "Private", "SemiPrivate", "Group"] as const;
export type TeachingMode = (typeof TEACHING_MODES)[number];

/** Where a class meets and who it is for. A new class is online and group unless staff choose otherwise. */
export const CLASS_DELIVERY_MODES = ["Online", "InPerson"] as const;
export type ClassDeliveryMode = (typeof CLASS_DELIVERY_MODES)[number];
export const CLASS_FORMATS = ["Group", "SemiPrivate", "Private"] as const;
export type ClassFormat = (typeof CLASS_FORMATS)[number];
/** Seats of each format; the API enforces the same limits (CourseClass.CapacityRange). */
export const CLASS_CAPACITY: Record<ClassFormat, { min: number; max: number }> = {
  Group: { min: 1, max: 10 },
  SemiPrivate: { min: 2, max: 4 },
  Private: { min: 1, max: 1 },
};

export interface RatingSummary {
  average: number;
  count: number;
}

export interface PublicCourseCard {
  id: number;
  programId?: number | null;
  name: string;
  programName: string;
  levelCode: string;
  language: string;
  shortDescription?: string | null;
  imageUrl?: string | null;
  teachingModes: TeachingMode[];
  sessionCount?: number | null;
  durationMinutes: number;
  capacity: number;
  feeAmount?: number | null;
  feeCurrency?: string | null;
  openClassCount: number;
  sortOrder?: number;
}

export interface PublicCourseTeacher {
  teacherProfileId: number;
  fullName: string;
  headline?: string | null;
  photoUrl?: string | null;
}

export interface PublicCourseClass {
  id: number;
  title: string;
  level: string;
  termName: string;
  teacherName?: string | null;
  capacity: number;
  seatsLeft: number;
}

export interface PublicCourseDetail {
  id: number;
  programId?: number | null;
  name: string;
  programName: string;
  programDescription?: string | null;
  levelCode: string;
  language: string;
  shortDescription?: string | null;
  description?: string | null;
  highlights: string[];
  audience?: string | null;
  syllabusSummary?: string | null;
  imageUrl?: string | null;
  teachingModes: TeachingMode[];
  sessionCount?: number | null;
  durationMinutes: number;
  capacity: number;
  feeAmount?: number | null;
  feeCurrency?: string | null;
  teachers: PublicCourseTeacher[];
  openClasses: PublicCourseClass[];
}

export interface CoursePublicProfileAdmin {
  courseId: number;
  courseName: string;
  programName: string;
  levelCode: string;
  courseIsActive: boolean;
  hasProfile: boolean;
  language?: string | null;
  shortDescription?: string | null;
  description?: string | null;
  highlights?: string | null;
  audience?: string | null;
  imageUrl?: string | null;
  teachingModes: TeachingMode[];
  isPublished: boolean;
  sortOrder: number;
}

export interface TeacherLanguage {
  language: string;
  levels: string[];
}

export interface PublicTeacherCard {
  id: number;
  fullName: string;
  headline?: string | null;
  photoUrl?: string | null;
  yearsOfExperience?: number | null;
  teachingModes: TeachingMode[];
  languages: TeacherLanguage[];
  rating: RatingSummary;
  sortOrder?: number;
}

export interface TeacherCourse {
  courseId?: number | null;
  name: string;
  level: string;
  isPublicCourse: boolean;
}

export interface PublicReview {
  id: number;
  authorName: string;
  rating: number;
  comment: string;
  createdAt: string;
}

export interface PublicTeacherDetail {
  id: number;
  userId: number;
  fullName: string;
  headline?: string | null;
  bio?: string | null;
  teachingStyle?: string | null;
  photoUrl?: string | null;
  yearsOfExperience?: number | null;
  teachingModes: TeachingMode[];
  languages: TeacherLanguage[];
  courses: TeacherCourse[];
  rating: RatingSummary;
  reviews: PublicReview[];
}

export interface TeacherProfileAdmin {
  userId: number;
  fullName: string;
  email: string;
  userIsActive: boolean;
  profileId?: number | null;
  headline?: string | null;
  bio?: string | null;
  teachingStyle?: string | null;
  photoUrl?: string | null;
  yearsOfExperience?: number | null;
  teachingModes: TeachingMode[];
  languages: TeacherLanguage[];
  isPublished: boolean;
  sortOrder: number;
  introVideoUrl?: string | null;
}

export type ReviewStatus = "Pending" | "Approved" | "Rejected";

export interface InstituteReviews {
  rating: RatingSummary;
  reviews: PublicReview[];
}

export interface MyReview {
  id: number;
  targetType: "Institute" | "Teacher";
  teacherUserId?: number | null;
  rating: number;
  comment: string;
  status: ReviewStatus;
  moderationNote?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

export interface ReviewEligibility {
  canReview: boolean;
  reason?: string | null;
  existing?: MyReview | null;
}

export interface ReviewAdmin {
  id: number;
  targetType: "Institute" | "Teacher";
  teacherUserId?: number | null;
  teacherName?: string | null;
  authorUserId: number;
  authorFullName: string;
  authorDisplayName: string;
  rating: number;
  comment: string;
  status: ReviewStatus;
  moderationNote?: string | null;
  createdAt: string;
  moderatedAt?: string | null;
}

export const PLACEMENT_REQUEST_STATUSES = [
  "New",
  "Contacted",
  "Scheduled",
  "Done",
  "Cancelled",
] as const;
export type PlacementRequestStatus = (typeof PLACEMENT_REQUEST_STATUSES)[number];

export interface PlacementRequestItem {
  id: number;
  firstName: string;
  lastName: string;
  phone: string;
  email?: string | null;
  age: number;
  language: string;
  currentLevel?: string | null;
  preferredMode: TeachingMode | "Any";
  preferredTime?: string | null;
  notes?: string | null;
  status: PlacementRequestStatus;
  staffNote?: string | null;
  smsStatus: "NotSent" | "Sent" | "Failed" | "Disabled";
  smsErrorCode?: string | null;
  createdAt: string;
  updatedAt?: string | null;
  requestedClassId?: number | null;
  requestedClassTitle?: string | null;
  requestedProgramId?: number | null;
  requestedProgramName?: string | null;
}

export interface PlacementRequestList {
  total: number;
  newCount: number;
  items: PlacementRequestItem[];
}
