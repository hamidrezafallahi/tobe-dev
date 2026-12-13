/** Types for the endpoints added with the redesign (see BackEnd/Application/Dtos/ClassroomDtos.cs). */

import type { MessageKey } from "@lib/i18n/messages";
import type { HomeworkInboxItem, ClassAssignmentItem, PlacementRequestItem, PublicReview, RatingSummary } from "@models/index";

export interface ClassSlot {
  dayOfWeek: number;
  start: string;
  end: string;
}

export interface AgendaStep {
  id: number;
  sortOrder: number;
  title: string;
  minutes: number;
}

export interface SessionAgenda {
  sessionId: number;
  topic?: string | null;
  steps: AgendaStep[];
  currentIndex?: number | null;
  stepStartedAt?: string | null;
}

export interface SessionVocabulary {
  languageId?: number;
  id: number;
  liveSessionId: number;
  word: string;
  ipa?: string | null;
  partOfSpeech?: string | null;
  meaning?: string | null;
  example?: string | null;
  createdAt: string;
  savedByMe: boolean;
}

/** A grammar lesson pinned in a live session; text comes from the lesson itself. */
export interface SessionGrammar {
  languageId?: number;
  id: number;
  liveSessionId: number;
  grammarLessonId: number;
  title: string;
  slug: string;
  level: string;
  summary: string;
  contentMd?: string | null;
  /** Drafts have no public page yet. */
  isPublished: boolean;
  createdAt: string;
  savedByMe: boolean;
}

/** One lesson in a student's "My grammar" list. */
export interface StudentGrammar {
  languageId?: number;
  id: number;
  grammarLessonId: number;
  title: string;
  slug: string;
  level: string;
  summary: string;
  isPublished: boolean;
  readMinutes: number;
  sourceSessionId?: number | null;
  createdAt: string;
}

export interface LobbyPerson {
  userId: number;
  fullName: string;
  isTeacher: boolean;
}

export interface SessionLobby {
  sessionId: number;
  classId: number;
  classTitle: string;
  level: string;
  courseName?: string | null;
  teacherUserId: number;
  teacherName: string;
  status: string;
  startedAt: string;
  occurrenceStartsAtUtc?: string | null;
  occurrenceEndsAtUtc?: string | null;
  sequenceNo?: number | null;
  totalSessions?: number | null;
  waitingRoomEnabled: boolean;
  lockJoin: boolean;
  agenda: SessionAgenda;
  inside: LobbyPerson[];
  homeworkDue: HomeworkInboxItem[];
  wordsDue: number;
  midcourseSurveyRequired?: boolean;
}

export interface SessionFeedback {
  rating: number;
  tags: string[];
  comment?: string | null;
  createdAt: string;
}

export interface SessionSummary {
  sessionId: number;
  classId: number;
  classTitle: string;
  level: string;
  teacherName: string;
  status: string;
  startedAt: string;
  endedAt?: string | null;
  sequenceNo?: number | null;
  totalSessions?: number | null;
  topic?: string | null;
  presentMinutes: number;
  sessionMinutes: number;
  suggestedAttendance?: string | null;
  talkMinutes: number;
  previousTalkMinutes?: number | null;
  words: SessionVocabulary[];
  wordsSaved: number;
  homework: ClassAssignmentItem[];
  nextSessionStartsAtUtc?: string | null;
  myFeedback?: SessionFeedback | null;
}

export interface StudentWord {
  languageId?: number;
  id: number;
  word: string;
  ipa?: string | null;
  meaning?: string | null;
  example?: string | null;
  box: number;
  dueAt: string;
  isDue: boolean;
  reviewCount: number;
  lastReviewedAt?: string | null;
  sourceSessionId?: number | null;
  createdAt: string;
}

export interface WordBankStats {
  total: number;
  dueCount: number;
  masteredCount: number;
  addedThisWeek: number;
}

export interface WordBank {
  stats: WordBankStats;
  items: StudentWord[];
}

export interface SearchHit {
  kind: string;
  id: number;
  title: string;
  subtitle?: string | null;
  url: string;
}

export interface StaffSessionRow {
  occurrenceId: number;
  classId: number;
  classTitle: string;
  level: string;
  teacherName?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  status: string;
  liveSessionId?: number | null;
  isLive: boolean;
  online: number;
  enrolled: number;
  deliveryMode?: string;
}

export interface StaffDashboard {
  currency: string;
  activeEnrollments: number;
  activatedThisWeek: number;
  openClasses: number;
  avgFillPercent: number;
  newPlacementRequests: number;
  oldestNewPlacementAt?: string | null;
  overdueInvoices: number;
  overdueAmount: number;
  todaySessions: StaffSessionRow[];
  newRequests: PlacementRequestItem[];
  almostFull: Array<{ classId: number; title: string; level: string; capacity: number; active: number; waitlist: number }>;
  topDebtors: Array<{
    studentUserId: number;
    studentName: string;
    phone?: string | null;
    remaining: number;
    daysOverdue: number;
    invoiceId: number;
    classTitle?: string | null;
  }>;
}

export interface TeacherSession {
  occurrenceId: number;
  classId: number;
  classTitle: string;
  level: string;
  startsAtUtc: string;
  endsAtUtc: string;
  sequenceNo: number;
  totalSessions: number;
  status: string;
  liveSessionId?: number | null;
  isLive: boolean;
  studentCount: number;
  waitlistCount: number;
  topic?: string | null;
  attendancePending: boolean;
  isMakeup: boolean;
  deliveryMode?: string;
}

export interface TeacherDashboard {
  today: TeacherSession[];
  next?: TeacherSession | null;
  todo: Array<{ kind: "grade" | "attendance" | "quiz" | string; title: string; subtitle: string; classId: number; targetId?: number | null; count: number }>;
  classes: Array<{
    classId: number;
    title: string;
    level: string;
    courseName?: string | null;
    termName?: string | null;
    capacity: number;
    activeCount: number;
    avgAttendancePercent?: number | null;
    /** "dayOfWeek|HH:mm|HH:mm" */
    slots: string[];
    ungradedCount: number;
    isLive: boolean;
    liveSessionId?: number | null;
    deliveryMode?: string;
    format?: string;
  }>;
}

export interface PublicScheduleItem {
  occurrenceId: number;
  programId?: number | null;
  programName?: string | null;
  classId: number;
  classTitle: string;
  level: string;
  courseId?: number | null;
  courseName?: string | null;
  teacherName?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  capacity: number;
  seatsLeft: number;
  isLive: boolean;
  deliveryMode?: string;
  format?: string;
}

export interface PublicSchedule {
  fromUtc: string;
  toUtc: string;
  termName?: string | null;
  items: PublicScheduleItem[];
}

export interface LibraryCatalogItem {
  id: number;
  title: string;
  description?: string | null;
  mediaType: number | string;
  mimeType: string;
  level?: string | null;
  isPublic: boolean;
  canOpen: boolean;
  classTitles: string[];
  uploadedByName: string;
  createdAt: string;
  filePath?: string | null;
  sizeBytes?: number | null;
}

export interface LibraryAdminItem {
  id: number;
  title: string;
  description?: string | null;
  mediaType: number | string;
  mimeType: string;
  filePath: string;
  level?: string | null;
  isPublic: boolean;
  classes: Array<{ classId: number; title: string }>;
  uploadedByName: string;
  createdAt: string;
  sizeBytes?: number | null;
}

export interface GrammarPractice {
  id: number;
  sortOrder: number;
  prompt: string;
  options: string[];
  correctIndex: number;
  explanation?: string | null;
}

export interface GrammarListItem {
  languageId?: number;
  id: number;
  title: string;
  slug: string;
  summary: string;
  level: string;
  isPublished: boolean;
  contentMd?: string | null;
  readMinutes: number;
  hasPdf: boolean;
  practiceCount: number;
}

export interface GrammarLessonFull {
  languageId?: number;
  id: number;
  title: string;
  slug: string;
  summary: string;
  contentHtml?: string | null;
  contentMd?: string | null;
  pdfPath?: string | null;
  level: string;
  isPublished: boolean;
  readMinutes: number;
  relatedCourseId?: number | null;
  relatedCourseName?: string | null;
  relatedCourseLevel?: string | null;
  relatedProgramId?: number | null;
  relatedProgramName?: string | null;
  relatedProgramIsPublic?: boolean;
  practice?: GrammarPractice[] | null;
  previous?: { slug: string; title: string; level: string } | null;
  next?: { slug: string; title: string; level: string } | null;
}

export interface PublicCourseClassFull {
  id: number;
  title: string;
  level: string;
  termName: string;
  teacherName?: string | null;
  capacity: number;
  seatsLeft: number;
  slots?: ClassSlot[] | null;
  courseId?: number | null;
  courseName?: string | null;
  programId?: number | null;
  programName?: string | null;
  deliveryMode?: string;
  format?: string;
}

export interface PublicTeacherDetailFull {
  id: number;
  userId: number;
  fullName: string;
  headline?: string | null;
  bio?: string | null;
  teachingStyle?: string | null;
  photoUrl?: string | null;
  yearsOfExperience?: number | null;
  teachingModes: string[];
  languages: Array<{ language: string; levels: string[] }>;
  courses: Array<{ courseId?: number | null; name: string; level: string; isPublicCourse: boolean }>;
  rating: RatingSummary;
  reviews: PublicReview[];
  introVideoUrl?: string | null;
  openClasses?: PublicCourseClassFull[] | null;
  ratingBreakdown?: number[] | null;
}

/** Media type enum from the API (0 Pdf, 1 Audio, 2 Video, 3 Document, 4 Worksheet) or its name. */
export function mediaKind(mediaType: number | string): "pdf" | "audio" | "video" | "doc" | "sheet" {
  if (typeof mediaType === "number") return (["pdf", "audio", "video", "doc", "sheet"] as const)[mediaType] ?? "doc";
  const m = String(mediaType).toLowerCase();
  if (m === "pdf" || m === "audio" || m === "video") return m;
  if (m === "worksheet") return "sheet";
  return "doc";
}

export const MEDIA_KEY: Record<ReturnType<typeof mediaKind>, MessageKey> = {
  pdf: "models.media.pdf",
  audio: "models.media.audio",
  video: "models.media.video",
  doc: "models.media.doc",
  sheet: "models.media.sheet",
};

export interface QuizResults {
  quizId: number;
  title: string;
  maxScore: number;
  isPublished: boolean;
  studentCount: number;
  completedCount: number;
  averagePercent?: number | null;
  rows: Array<{ studentUserId: number; studentName: string; score?: number | null; correctCount?: number | null; totalQuestions?: number | null; completedAt?: string | null }>;
  notTaken: Array<{ studentUserId: number; studentName: string }>;
}

export interface VocabularyWord {
  languageId?: number;
  id: number;
  word: string;
  meaning: string;
  ipa?: string | null;
  example?: string | null;
  /** CEFR code where the word is most often met; null when unknown. */
  level?: string | null;
  partOfSpeech?: string | null;
  /** False for a teacher's draft (not on the public page yet). */
  isPublished?: boolean;
  /** Whether the viewer may edit it (staff: every word; a teacher: their own drafts). */
  canEdit?: boolean;
}

export interface VocabularyLevelCount {
  level: string | null;
  count: number;
}

export interface VocabularyList {
  records: VocabularyWord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  /** Matches per level for the current search, ignoring the level filter. */
  levelCounts: VocabularyLevelCount[];
}
