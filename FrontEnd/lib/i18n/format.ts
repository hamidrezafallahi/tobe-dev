import * as faFmt from "@lib/fa";
import type { Locale } from "@lib/i18n/locale";
import { translate } from "@lib/i18n/messages";

/*
 * Locale-aware formatting. Persian keeps the lib/fa.ts helpers (Persian digits, Jalali calendar); English uses
 * Latin digits and the Gregorian calendar. Client components get these from useI18n(), server components from
 * getI18n() (lib/i18n/server.ts), so a page always formats in the locale it is rendered for.
 */

type DateIn = string | Date | null | undefined;

function parse(value: DateIn): Date | null {
  if (!value) return null;
  if (value instanceof Date) return Number.isNaN(value.getTime()) ? null : value;
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
  if (dateOnly) {
    return new Date(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3]), 12, 0, 0);
  }
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d;
}

/** The API stores UTC but sends it with no zone; read as local time, a new notification looks hours old in Iran. */
function parseServerTime(value: DateIn): Date | null {
  if (typeof value !== "string") return parse(value);
  const zoneless = /T\d{2}:\d{2}/.test(value) && !/(Z|[+-]\d{2}(:?\d{2})?)$/i.test(value.trim());
  return parse(zoneless ? `${value.trim()}Z` : value);
}

const enCache = new Map<string, Intl.DateTimeFormat>();
function enFmt(opts: Intl.DateTimeFormatOptions): Intl.DateTimeFormat {
  const key = JSON.stringify(opts);
  let f = enCache.get(key);
  if (!f) {
    f = new Intl.DateTimeFormat("en-US", opts);
    enCache.set(key, f);
  }
  return f;
}

const faCache = new Map<string, Intl.DateTimeFormat>();
function faIntl(opts: Intl.DateTimeFormatOptions): Intl.DateTimeFormat {
  const key = JSON.stringify(opts);
  let f = faCache.get(key);
  if (!f) {
    f = new Intl.DateTimeFormat("fa-IR-u-ca-persian-nu-arabext", opts);
    faCache.set(key, f);
  }
  return f;
}

function hm(d: Date) {
  return `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
}

/** Saturday-first weekday names in English (same order as WEEKDAYS_FA). */
const WEEKDAYS_EN = ["Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];

export type Formatter = ReturnType<typeof makeFormatter>;

export function makeFormatter(locale: Locale) {
  const en = locale === "en";
  const tr = (path: string, vars?: Record<string, string | number>) => translate(locale, path, vars);

  /** Digits in the locale's script; "." becomes the Persian decimal separator in Persian. */
  const num = (value: string | number | null | undefined) => (en ? (value == null ? "" : String(value)) : faFmt.fa(value));
  /** Digits only (keeps ":" "." "-"): times, codes. */
  const digits = (value: string | number | null | undefined) => (en ? (value == null ? "" : String(value)) : faFmt.faT(value));

  const grp = (n: number | null | undefined) => {
    if (!en) return faFmt.grp(n);
    if (n === null || n === undefined || Number.isNaN(n)) return "—";
    const sign = n < 0 ? "-" : "";
    return sign + Math.round(Math.abs(n)).toLocaleString("en-US");
  };

  const pct = (n: number | null | undefined) => {
    if (!en) return faFmt.pct(n);
    if (n === null || n === undefined || Number.isNaN(n)) return "—";
    return `${Math.round(n)}%`;
  };

  const currencyLabel = (currency?: string | null) => {
    if (!currency || currency === "IRR") return tr("fmt.rial");
    if (currency === "IRT") return tr("fmt.toman");
    return currency;
  };

  const millions = (n: number | null | undefined) => {
    if (n === null || n === undefined) return "—";
    const m = n / 1_000_000;
    return num(Math.abs(m) >= 100 ? Math.round(m) : Math.round(m * 10) / 10);
  };

  const fmtDate = (value: DateIn, withYear = true) => {
    if (!en) return faFmt.dateFa(value, withYear);
    const d = parse(value);
    if (!d) return "—";
    return enFmt(withYear ? { day: "numeric", month: "short", year: "numeric" } : { day: "numeric", month: "short" }).format(d);
  };

  const fmtDayDate = (value: DateIn) => {
    if (!en) return faFmt.dayDateFa(value);
    const d = parse(value);
    if (!d) return "—";
    return enFmt({ weekday: "long", day: "numeric", month: "short" }).format(d);
  };

  const fmtFullDate = (value: DateIn) => {
    if (!en) return faFmt.fullDateFa(value);
    const d = parse(value);
    if (!d) return "—";
    return enFmt({ weekday: "long", day: "numeric", month: "short", year: "numeric" }).format(d);
  };

  const fmtTime = (value: DateIn) => {
    if (!en) return faFmt.timeFa(value);
    const d = parse(value);
    return d ? hm(d) : "—";
  };

  const fmtTimeRange = (start: DateIn, end: DateIn) => tr("fmt.range", { from: fmtTime(start), to: fmtTime(end) });

  const fmtWeekday = (value: DateIn) => {
    if (!en) return faFmt.weekdayFa(value);
    const d = parse(value);
    return d ? enFmt({ weekday: "long" }).format(d) : "—";
  };

  /** Any Intl date format in the locale's calendar and digits (Jalali + Persian digits / Gregorian + Latin). */
  const fmtIntl = (value: DateIn, opts: Intl.DateTimeFormatOptions) => {
    const d = parse(value);
    if (!d) return "—";
    return (en ? enFmt(opts) : faIntl(opts)).format(d);
  };

  /** Saturday-first weekday names (index = satIndex(jsDay)). */
  const weekdays = en ? WEEKDAYS_EN : faFmt.WEEKDAYS_FA;

  const relDay = (value: DateIn) => {
    const d = parse(value);
    if (!d) return "—";
    const today = new Date();
    const a = new Date(today.getFullYear(), today.getMonth(), today.getDate()).getTime();
    const b = new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
    const diff = Math.round((b - a) / 86_400_000);
    if (diff === 0) return tr("fmt.today");
    if (diff === 1) return tr("fmt.tomorrow");
    if (diff === -1) return tr("fmt.yesterday");
    return fmtDayDate(d);
  };

  const ago = (value: DateIn) => {
    const d = parseServerTime(value);
    if (!d) return "—";
    const s = Math.round((Date.now() - d.getTime()) / 1000);
    if (s < 60) return tr("fmt.justNow");
    const m = Math.round(s / 60);
    if (m < 60) return tr("fmt.minutesAgo", { count: m });
    const h = Math.round(m / 60);
    if (h < 24) return tr("fmt.hoursAgo", { count: h });
    const days = Math.round(h / 24);
    if (days === 1) return tr("fmt.yesterday");
    if (days < 30) return tr("fmt.daysAgo", { count: days });
    return fmtDate(d);
  };

  const timeLeft = (value: DateIn) => {
    const d = parse(value);
    if (!d) return "—";
    const s = Math.round((d.getTime() - Date.now()) / 1000);
    if (s <= 0) return tr("fmt.past");
    const m = Math.round(s / 60);
    if (m < 60) return tr("fmt.minutesLeft", { count: m });
    const h = Math.round(m / 60);
    if (h < 48) return tr("fmt.hoursLeft", { count: h });
    return tr("fmt.daysLeft", { count: Math.round(h / 24) });
  };

  /** mm:ss / h:mm:ss */
  const clock = (totalSeconds: number) => (en ? faFmt.clockFa(totalSeconds).replace(/[۰-۹]/g, (c) => String(c.charCodeAt(0) - 0x06f0)) : faFmt.clockFa(totalSeconds));

  /** Joins names as "a، b و c" / "a, b and c". */
  const list = (items: string[]) => {
    if (items.length <= 1) return items[0] ?? "";
    return tr("fmt.listAnd", { head: items.slice(0, -1).join(tr("fmt.listSep")), last: items[items.length - 1] });
  };

  /** A schedule slot (dayOfWeek 0 = Sunday): "شنبه ۱۸:۰۰ تا ۱۹:۳۰" / "Saturday 18:00–19:30". */
  const slot = (day: number, start: string, end?: string) => {
    const name = weekdays[faFmt.satIndex(day)];
    return end ? `${name} ${tr("fmt.range", { from: digits(start), to: digits(end) })}` : `${name} ${digits(start)}`;
  };

  /** Groups slots with the same time: "شنبه و دوشنبه · ۱۸:۰۰ تا ۱۹:۳۰". */
  const fmtSlots = (slots: Array<{ dayOfWeek: number; start: string; end: string }> | undefined | null) => {
    if (!slots || slots.length === 0) return "";
    const byTime = new Map<string, number[]>();
    for (const s of slots) {
      const k = `${s.start}|${s.end}`;
      byTime.set(k, [...(byTime.get(k) ?? []), s.dayOfWeek]);
    }
    return [...byTime.entries()]
      .map(([k, days]) => {
        const [start, end] = k.split("|");
        const names = [...new Set(days)].sort((a, b) => faFmt.satIndex(a) - faFmt.satIndex(b)).map((d) => weekdays[faFmt.satIndex(d)]);
        return `${list(names)} · ${tr("fmt.range", { from: digits(start), to: digits(end) })}`;
      })
      .join(" | ");
  };

  /** File size in KB/MB. */
  const fileSize = (bytes: number | null | undefined) => {
    if (!bytes) return "";
    if (bytes < 1024 * 1024) return tr("fmt.kb", { count: Math.max(1, Math.round(bytes / 1024)) });
    return tr("fmt.mb", { count: Math.round((bytes / 1024 / 1024) * 10) / 10 });
  };

  /** Role name (Student, Teacher, Staff, Director, Developer). */
  const roleLabel = (role: string | null | undefined) => (role ? translate(locale, `models.role.${role}`) : "");

  return {
    num,
    digits,
    grp,
    pct,
    currencyLabel,
    millions,
    fmtDate,
    fmtDayDate,
    fmtFullDate,
    fmtTime,
    fmtTimeRange,
    fmtWeekday,
    fmtIntl,
    weekdays,
    relDay,
    ago,
    timeLeft,
    clock,
    list,
    slot,
    fmtSlots,
    fileSize,
    roleLabel,
  };
}

const cache = new Map<Locale, Formatter>();
export function formatterFor(locale: Locale): Formatter {
  let f = cache.get(locale);
  if (!f) {
    f = makeFormatter(locale);
    cache.set(locale, f);
  }
  return f;
}
