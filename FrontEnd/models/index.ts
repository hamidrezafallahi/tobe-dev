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
}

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

export const ENROLLMENT_STATUSES: EnrollmentStatus[] = [
  "PendingPayment",
  "Active",
  "Suspended",
  "Dropped",
  "Completed",
  "TransferredOut",
];

export const ENROLLMENT_STATUS_LABELS: Record<EnrollmentStatus, string> = {
  PendingPayment: "در انتظار پرداخت",
  Active: "فعال",
  Suspended: "معلق",
  Dropped: "انصراف",
  Completed: "تکمیل‌شده",
  TransferredOut: "انتقال‌یافته",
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

export interface OccurrenceItem {
  id: number;
  classId: number;
  classTitle?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  sequenceNo: number;
  sourceScheduleId?: number | null;
  status: OccurrenceStatus | string;
  liveSessionId?: number | null;
  titleOverride?: string | null;
  isMakeup: boolean;
}

export interface GrammarItem {
  id: string;
  slug: string;
  title: string;
  summary?: string;
  level?: string;
  pdfUrl?: string;
  contentHtml?: string;
}

export interface LibraryItem {
  id: string;
  title: string;
  description?: string;
  mediaType: "pdf" | "audio" | "video" | "other";
  fileUrl: string;
  requiresAuth?: boolean;
}

export interface ChatMessage {
  id: string;
  userId: string;
  userName: string;
  text: string;
  sentAt: string;
}

export interface ParticipantMediaPermission {
  userId: string;
  canAudio: boolean;
  canVideo: boolean;
}
