import type { Locale } from "@lib/i18n/locale";
import { localeIntlTag } from "@lib/i18n/locale";
import type {
  ApiResponse,
  PlacementRequestStatus,
  ReviewStatus,
  TeachingMode,
} from "@models/index";

/** i18n key for a teaching mode label (site.mode*). */
export function teachingModeKey(mode: TeachingMode | "Any"): string {
  return `site.mode${mode}`;
}

export function reviewStatusKey(status: ReviewStatus): string {
  return `site.status${status}`;
}

export const placementStatusLabel: Record<PlacementRequestStatus, string> = {
  New: "جدید",
  Contacted: "تماس گرفته شد",
  Scheduled: "زمان تعیین سطح هماهنگ شد",
  Done: "انجام شد",
  Cancelled: "لغو شد",
};

export function formatNumber(value: number, locale: Locale): string {
  try {
    return new Intl.NumberFormat(localeIntlTag(locale)).format(value);
  } catch {
    return String(value);
  }
}

/** Tuition: IRR amounts are shown as "۴٬۵۰۰٬۰۰۰ ریال" (fa) / "4,500,000 IRR" (en). */
export function formatFee(
  amount: number | null | undefined,
  currency: string | null | undefined,
  locale: Locale
): string | null {
  if (amount == null) return null;
  const cur = currency || "IRR";
  const unit = locale === "fa" && cur === "IRR" ? "ریال" : cur;
  return `${formatNumber(amount, locale)} ${unit}`;
}

export function formatDate(iso: string, locale: Locale): string {
  try {
    return new Intl.DateTimeFormat(localeIntlTag(locale), { dateStyle: "medium" }).format(
      new Date(iso)
    );
  } catch {
    return iso;
  }
}

/** Mirrors backend PlacementRequest.NormalizeIranMobile (client-side hint only). */
export function normalizeIranMobile(raw: string): string | null {
  const digits = Array.from(raw.trim())
    .map((ch) => {
      const code = ch.charCodeAt(0);
      if (code >= 0x06f0 && code <= 0x06f9) return String(code - 0x06f0);
      if (code >= 0x0660 && code <= 0x0669) return String(code - 0x0660);
      return ch;
    })
    .join("")
    .replace(/[\s\-()+‌]/g, "");
  if (!/^\d+$/.test(digits)) return null;
  let value = digits;
  if (value.startsWith("0098")) value = `0${value.slice(4)}`;
  else if (value.startsWith("98") && value.length === 12) value = `0${value.slice(2)}`;
  else if (value.startsWith("9") && value.length === 10) value = `0${value}`;
  return /^09\d{9}$/.test(value) ? value : null;
}

/** Extracts `error` from an RTK Query mutation/query result (success → null). */
export function apiErrorOf(
  result: { data?: ApiResponse<unknown> } | { error?: unknown }
): { message: string | null; status?: number } | null {
  if ("data" in result && result.data?.isSuccess) return null;
  if ("data" in result && result.data && !result.data.isSuccess) {
    return { message: result.data.error ?? null };
  }
  if ("error" in result && result.error && typeof result.error === "object") {
    const err = result.error as { status?: number | string; data?: unknown };
    const data = err.data as ApiResponse<unknown> | undefined;
    return {
      message: data && typeof data === "object" ? (data.error ?? null) : null,
      status: typeof err.status === "number" ? err.status : undefined,
    };
  }
  return { message: null };
}
