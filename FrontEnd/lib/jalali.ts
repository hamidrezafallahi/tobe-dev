/**
 * P090 — Jalali (Persian calendar) display for Staff operational dates.
 * Storage/API remain Gregorian ISO; UI shows شمسی.
 */

const DATE_ONLY = /^(\d{4})-(\d{2})-(\d{2})/;

/** Parse ISO date-only or datetime without UTC day-shift for date-only values. */
export function parseOperationalDate(value: string): Date | null {
  if (!value) return null;
  const m = DATE_ONLY.exec(value.trim());
  if (m && (value.length === 10 || value[10] === "T" || value[10] === " ")) {
    const y = Number(m[1]);
    const mo = Number(m[2]);
    const d = Number(m[3]);
    if (!y || mo < 1 || mo > 12 || d < 1 || d > 31) return null;
    // Noon local avoids DST edge cases when formatting date-only.
    return new Date(y, mo - 1, d, 12, 0, 0);
  }
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

const jalaliDateFormatter = new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

const jalaliDateTimeFormatter = new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
  hour: "2-digit",
  minute: "2-digit",
});

/** Format as Jalali date, e.g. ۱۴۰۵/۰۵/۲۴ */
export function formatJalaliDate(value: string): string {
  const date = parseOperationalDate(value);
  if (!date) return value;
  try {
    return jalaliDateFormatter.format(date);
  } catch {
    return value;
  }
}

/** Format as Jalali date+time for timestamps. */
export function formatJalaliDateTime(value: string): string {
  const date = parseOperationalDate(value);
  if (!date) return value;
  try {
    return jalaliDateTimeFormatter.format(date);
  } catch {
    return value;
  }
}

/** Latin-digit Jalali YYYY/MM/DD for tests and machine-readable hints. */
export function formatJalaliDateLatn(value: string): string {
  const date = parseOperationalDate(value);
  if (!date) return value;
  try {
    return new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      numberingSystem: "latn",
    }).format(date);
  } catch {
    return value;
  }
}
