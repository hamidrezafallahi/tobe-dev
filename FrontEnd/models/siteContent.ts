/** Site content managed from the panel: FAQ, contact inbox, announcement bar, theme, backups. Mirrors SiteContentDtos.cs. */

export interface PagedList<T> {
  records: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

export interface Faq {
  id: number;
  isActive: boolean;
  question: string;
  answer: string;
  displayOrder: number;
  lastModified?: string | null;
}

export interface ContactRequest {
  id: number;
  isActive: boolean;
  firstName: string;
  lastName: string;
  phoneNumber: string;
  email?: string | null;
  address?: string | null;
  preferredContactTime?: string | null;
  message?: string | null;
  isReviewed: boolean;
  adminNote?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

export interface ContactRequestList extends PagedList<ContactRequest> {
  unreviewedCount: number;
}

export interface SiteFeedback {
  id: number;
  message: string;
  /** The day only (YYYY-MM-DD): the time is not kept, so it cannot point to the sender. */
  submittedOn: string;
}

export type SiteFeedbackList = PagedList<SiteFeedback>;

export interface AnnouncementBar {
  id: number;
  isActive: boolean;
  messageFa: string;
  messageEn: string;
  linkUrl: string;
  backgroundImageUrl: string;
  backgroundColor: string;
  textColor: string;
  heightPx: number;
  startsAt?: string | null;
  endsAt?: string | null;
  displayOrder: number;
  createdAt: string;
  updatedAt?: string | null;
}

export const THEME_COLOR_KEYS = [
  "primaryColor",
  "secondaryColor",
  "highlightColor",
  "neutralColor",
  "successColor",
  "errorColor",
  "warningColor",
  "infoColor",
  "surfaceColor",
  "surfaceMutedColor",
  "borderColor",
  "textColor",
  "textMutedColor",
] as const;

export type ThemeColorKey = (typeof THEME_COLOR_KEYS)[number];
export type ThemePalette = Record<ThemeColorKey, string>;

export interface ThemeSetting extends ThemePalette {
  id: number;
  isActive: boolean;
  name: string;
  /** Font keys (lib/fontCatalog.ts); absent on rows from an older API. */
  fontFamily?: string;
  headingFontFamily?: string;
  bodyTextSize?: string;
  bodyTextSizePx?: number | null;
  headingTextSize?: string;
  headingTextSizePx?: number | null;
  /** 100…1000, or null for the designed weights. */
  bodyFontWeight?: number | null;
  headingFontWeight?: number | null;
  createdAt: string;
  updatedAt?: string | null;
}

export type BackupKind = "database" | "full" | "auto" | "pre-restore";

export interface BackupFile {
  fileName: string;
  sizeBytes: number;
  createdAtUtc: string;
  kind: BackupKind;
}

export interface BackupList {
  items: BackupFile[];
  totalCount: number;
  totalBytes: number;
}

export interface BackupSettings {
  autoEnabled: boolean;
  hourUtc: number;
  keepCount: number;
  lastAutoBackupUtc?: string | null;
  lastAutoErrorUtc?: string | null;
  lastAutoError?: string | null;
  lastAutoErrorCode?: string | null;
  lastDownloadedUtc?: string | null;
}

export interface RestoreResult {
  safetyBackupFileName: string;
  restoredFileCount: number;
}
