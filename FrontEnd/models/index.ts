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
  isLive?: boolean;
  sessionId?: string;
}

export interface ScheduleItem {
  id: string;
  classId: string;
  classTitle: string;
  teacherName: string;
  startAt: string;
  endAt: string;
  room?: string;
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
