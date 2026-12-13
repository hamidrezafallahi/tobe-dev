/** Persian-first formatting helpers for the redesign (digits, money, Jalali dates, relative time). */

const FD = "۰۱۲۳۴۵۶۷۸۹";

/** Latin → Persian digits; "." becomes the Persian decimal separator. */
export function fa(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return "";
  return String(value)
    .replace(/\d/g, (d) => FD[Number(d)])
    .replace(/\./g, "٫");
}

/** Persian digits but keeps ":" "." "-" (times, codes). */
export function faT(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return "";
  return String(value).replace(/\d/g, (d) => FD[Number(d)]);
}

/** Grouped integer with Persian separators: 18000000 → ۱۸٬۰۰۰٬۰۰۰ */
export function grp(n: number | null | undefined): string {
  if (n === null || n === undefined || Number.isNaN(n)) return "—";
  const sign = n < 0 ? "-" : "";
  const s = Math.round(Math.abs(n))
    .toString()
    .replace(/\B(?=(\d{3})+(?!\d))/g, "٬");
  return sign + fa(s);
}

export function pct(n: number | null | undefined): string {
  if (n === null || n === undefined || Number.isNaN(n)) return "—";
  return `${fa(Math.round(n))}٪`;
}

/** Money label: IRR → "ریال", otherwise the currency code. */
export function currencyLabel(currency?: string | null): string {
  if (!currency || currency === "IRR") return "ریال";
  if (currency === "IRT") return "تومان";
  return currency;
}

/** Millions with one decimal, for report figures: 216000000 → ۲۱۶ */
export function millions(n: number | null | undefined): string {
  if (n === null || n === undefined) return "—";
  const m = n / 1_000_000;
  return fa(Math.abs(m) >= 100 ? Math.round(m) : Math.round(m * 10) / 10);
}

function parse(value: string | Date | null | undefined): Date | null {
  if (!value) return null;
  if (value instanceof Date) return Number.isNaN(value.getTime()) ? null : value;
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
  if (dateOnly) {
    return new Date(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3]), 12, 0, 0);
  }
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d;
}

const fmtCache = new Map<string, Intl.DateTimeFormat>();
function fmt(opts: Intl.DateTimeFormatOptions): Intl.DateTimeFormat {
  const key = JSON.stringify(opts);
  let f = fmtCache.get(key);
  if (!f) {
    f = new Intl.DateTimeFormat("fa-IR-u-ca-persian-nu-arabext", opts);
    fmtCache.set(key, f);
  }
  return f;
}

/** ۲۵ مهر ۱۴۰۵ */
export function dateFa(value: string | Date | null | undefined, withYear = true): string {
  const d = parse(value);
  if (!d) return "—";
  return fmt(withYear ? { day: "numeric", month: "long", year: "numeric" } : { day: "numeric", month: "long" }).format(d);
}

/** شنبه ۲۵ مهر */
export function dayDateFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  return fmt({ weekday: "long", day: "numeric", month: "long" }).format(d);
}

/** شنبه ۲۵ مهر ۱۴۰۵ */
export function fullDateFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  return fmt({ weekday: "long", day: "numeric", month: "long", year: "numeric" }).format(d);
}

/** ۱۸:۰۰ */
export function timeFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  return faT(`${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`);
}

/** "۱۸:۰۰ تا ۱۹:۳۰" */
export function timeRangeFa(start: string | Date | null | undefined, end: string | Date | null | undefined): string {
  return `${timeFa(start)} تا ${timeFa(end)}`;
}

export function weekdayFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  return fmt({ weekday: "long" }).format(d);
}

/** Saturday-first weekday names (index = (jsDay + 1) % 7). */
export const WEEKDAYS_FA = ["شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه"];

/** JS getDay() (0 = Sunday) → Saturday-first index. */
export function satIndex(jsDay: number): number {
  return (jsDay + 1) % 7;
}

/** "امروز" / "فردا" / "دیروز" / weekday + date. */
export function relDayFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  const today = new Date();
  const a = new Date(today.getFullYear(), today.getMonth(), today.getDate()).getTime();
  const b = new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
  const diff = Math.round((b - a) / 86_400_000);
  if (diff === 0) return "امروز";
  if (diff === 1) return "فردا";
  if (diff === -1) return "دیروز";
  return dayDateFa(d);
}

/** "۳ ساعت پیش" / "۲ روز پیش" / "همین حالا" */
export function agoFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  const s = Math.round((Date.now() - d.getTime()) / 1000);
  if (s < 60) return "همین حالا";
  const m = Math.round(s / 60);
  if (m < 60) return `${fa(m)} دقیقه پیش`;
  const h = Math.round(m / 60);
  if (h < 24) return `${fa(h)} ساعت پیش`;
  const days = Math.round(h / 24);
  if (days === 1) return "دیروز";
  if (days < 30) return `${fa(days)} روز پیش`;
  return dateFa(d);
}

/** "۵ ساعت مانده" / "۲ روز مانده" / "گذشته" */
export function leftFa(value: string | Date | null | undefined): string {
  const d = parse(value);
  if (!d) return "—";
  const s = Math.round((d.getTime() - Date.now()) / 1000);
  if (s <= 0) return "گذشته";
  const m = Math.round(s / 60);
  if (m < 60) return `${fa(m)} دقیقه مانده`;
  const h = Math.round(m / 60);
  if (h < 48) return `${fa(h)} ساعت مانده`;
  return `${fa(Math.round(h / 24))} روز مانده`;
}

/** mm:ss / h:mm:ss in Persian digits. */
export function clockFa(totalSeconds: number): string {
  const s = Math.max(0, Math.floor(totalSeconds));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const sec = s % 60;
  const mm = String(m).padStart(2, "0");
  const ss = String(sec).padStart(2, "0");
  return faT(h > 0 ? `${h}:${mm}:${ss}` : `${mm}:${ss}`);
}

/** Turns a schedule slot "6|18:00|19:30" (dayOfWeek 0=Sunday) into "شنبه ۱۸:۰۰ تا ۱۹:۳۰". */
export function slotFa(day: number, start: string, end?: string): string {
  const name = WEEKDAYS_FA[satIndex(day)];
  return `${name} ${faT(start)}${end ? ` تا ${faT(end)}` : ""}`;
}

/** Groups slots with the same time: "شنبه و دوشنبه · ۱۸:۰۰ تا ۱۹:۳۰". */
export function slotsFa(slots: Array<{ dayOfWeek: number; start: string; end: string }> | undefined | null): string {
  if (!slots || slots.length === 0) return "";
  const byTime = new Map<string, number[]>();
  for (const s of slots) {
    const k = `${s.start}|${s.end}`;
    byTime.set(k, [...(byTime.get(k) ?? []), s.dayOfWeek]);
  }
  return [...byTime.entries()]
    .map(([k, days]) => {
      const [start, end] = k.split("|");
      const names = [...new Set(days)]
        .sort((a, b) => satIndex(a) - satIndex(b))
        .map((d) => WEEKDAYS_FA[satIndex(d)]);
      const joined = names.length > 1 ? `${names.slice(0, -1).join("، ")} و ${names[names.length - 1]}` : names[0];
      return `${joined} · ${faT(start)} تا ${faT(end)}`;
    })
    .join(" | ");
}

/** Persian/Arabic digits → Latin (for parsing inputs). */
export function toLatinDigits(value: string): string {
  return value
    .replace(/[۰-۹]/g, (d) => String(d.charCodeAt(0) - 0x06f0))
    .replace(/[٠-٩]/g, (d) => String(d.charCodeAt(0) - 0x0660));
}


/** Display Iranian mobile numbers without their country/trunk prefix; keep invalid input for validation. */
export function iranMobileInput(value: string): string {
  return toLatinDigits(value.trim()).replace(/^(?:\+98|0)(?=9[0-9]{9}$)/, "");
}

/** Only ten local digits starting with 9 are accepted by the admin mobile form. */
export function isIranMobile(value: string): boolean {
  return /^9[0-9]{9}$/.test(value);
}

/** Convert a validated local mobile number to the API's international format. */
export function iranMobileForApi(value: string): string | null {
  return isIranMobile(value) ? "+98" + value : null;
}

/** Free-form international telephone input. Preserve the country code and separators.
 * Only the legacy bare Iranian mobile form is expanded for compatibility.
 * The API's libphonenumber normalizer remains authoritative for country-specific validation.
 */
export function userPhoneInput(value: string): string {
  return toLatinDigits(value);
}

export function userPhoneForApi(value: string): string | null {
  const raw = userPhoneInput(value).trim();
  if (!raw) return null;
  if (/^9[0-9]{9}$/.test(raw)) return "+98" + raw;
  return raw;
}

/** Basic input shape for contact forms; server libphonenumber performs full validation.
 * Preserve the old local Iranian input option; all other national numbers need a country code.
 */
export function publicContactPhoneForApi(value: string): string | null {
  const raw = userPhoneForApi(value);
  if (!raw || raw.length > 128 || !/^\+?[0-9 ()-]+$/.test(raw)) return null;
  let compact = raw.replace(/[ ()-]/g, "");
  if (/^9[0-9]{9}$/.test(compact)) compact = "+98" + compact;
  if (/^989[0-9]{9}$/.test(compact)) compact = "+" + compact;
  if (compact.startsWith("00")) compact = "+" + compact.slice(2);
  if (/^\+[1-9][0-9]{1,14}$/.test(compact) || /^0[1-9][0-9]{5,13}$/.test(compact))
    return raw.startsWith("+") || raw.startsWith("00") ? raw : compact;
  return null;
}

/** "First L." public display name. */
export function shortName(full: string | null | undefined): string {
  const parts = (full ?? "").trim().split(/\s+/);
  if (parts.length < 2) return parts[0] ?? "";
  return `${parts[0]} ${parts[parts.length - 1][0]}.`;
}

/** File size in KB/MB, Persian. */
export function sizeFa(bytes: number | null | undefined): string {
  if (!bytes) return "";
  if (bytes < 1024 * 1024) return `${fa(Math.max(1, Math.round(bytes / 1024)))} کیلوبایت`;
  return `${fa(Math.round((bytes / 1024 / 1024) * 10) / 10)} مگابایت`;
}

export const ROLE_FA: Record<string, string> = {
  Student: "زبان‌آموز",
  Teacher: "استاد",
  Staff: "کارمند",
  Director: "مدیر",
  Developer: "توسعه‌دهنده",
};
