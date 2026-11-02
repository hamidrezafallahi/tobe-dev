"use client";

import dynamic from "next/dynamic";

import { useI18n } from "@lib/i18n/useI18n";

// The library reads `window` while rendering, so it can only run in the browser.
const DatePicker = dynamic(() => import("react-persian-range-picker").then((m) => m.DatePicker), { ssr: false });
const TimePicker = dynamic(() => import("react-persian-range-picker").then((m) => m.TimePicker), { ssr: false });

/*
 * Jalali (Persian UI) or Gregorian (English UI) pickers that read and write the same strings the native inputs used, so callers and
 * API payloads stay Gregorian: "YYYY-MM-DD" (date), "YYYY-MM-DDTHH:mm" (date + time) and "HH:mm"
 * (time), all in the viewer's local time. The library works in Unix ms; conversion happens here.
 */

const p2 = (n: number) => String(n).padStart(2, "0");
// The library paints its popup white regardless of theme, so only the accent follows the site theme.
const COLORS = { primaryColor: "var(--teal)", highlightColor: "var(--teal-0)", tertiaryColor: "#526372", backgroundColor: "#fff" };

function toMs(v: number | string | null): number | null {
  if (v === null || v === "") return null;
  const ms = typeof v === "number" ? v : new Date(v).getTime();
  return Number.isFinite(ms) ? ms : null;
}

export function dateToMs(s: string): number | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2}))?/.exec(s);
  if (!m) return null;
  return new Date(+m[1], +m[2] - 1, +m[3], m[4] ? +m[4] : 0, m[5] ? +m[5] : 0).getTime();
}

export function msToDate(ms: number, withTime = false) {
  const d = new Date(ms);
  const day = `${d.getFullYear()}-${p2(d.getMonth() + 1)}-${p2(d.getDate())}`;
  return withTime ? `${day}T${p2(d.getHours())}:${p2(d.getMinutes())}` : day;
}

function timeToMs(s: string): number | null {
  const m = /^(\d{2}):(\d{2})/.exec(s);
  if (!m) return null;
  const d = new Date();
  d.setHours(+m[1], +m[2], 0, 0);
  return d.getTime();
}

/** Keeps native `required` validation working: the picker itself has no form control. */
function RequiredProxy({ value, required }: { value: string; required?: boolean }) {
  if (!required) return null;
  return <input className="dtp-req" tabIndex={-1} aria-hidden="true" value={value} required onChange={() => undefined} />;
}

type Props = { value: string; onChange: (v: string) => void; required?: boolean; disabled?: boolean; placeholder?: string; className?: string; style?: React.CSSProperties };

/** The picker calendar follows the UI language. */
function useCalendar() {
  const { t, locale } = useI18n();
  return { t, calendarType: locale === "fa" ? ("jalali" as const) : ("gregorian" as const) };
}

/** Date picker; value is a Gregorian "YYYY-MM-DD" string ("" when empty). */
export function DateField({ value, onChange, required, disabled, placeholder, className, style }: Props) {
  const { t, calendarType } = useCalendar();
  return (
    <div className={`inp dtp ${className ?? ""}`} style={style}>
      <DatePicker
        calendarType={calendarType}
        exportType="timeStamp"
        value={dateToMs(value)}
        onChange={(v) => {
          const ms = toMs(v);
          onChange(ms === null ? "" : msToDate(ms));
        }}
        allowClear={!required}
        disabled={disabled}
        placeholder={placeholder ?? t("kit.pickDate")}
        {...COLORS}
      />
      <RequiredProxy value={value} required={required} />
    </div>
  );
}

/** Date + time picker; value is a local "YYYY-MM-DDTHH:mm" string ("" when empty). */
export function DateTimeField({ value, onChange, required, disabled, placeholder, className, style }: Props) {
  const { t, calendarType } = useCalendar();
  return (
    <div className={`inp dtp ${className ?? ""}`} style={style}>
      <DatePicker
        calendarType={calendarType}
        exportType="timeStamp"
        showTime
        value={dateToMs(value)}
        onChange={(v) => {
          const ms = toMs(v);
          onChange(ms === null ? "" : msToDate(ms, true));
        }}
        allowClear={!required}
        disabled={disabled}
        placeholder={placeholder ?? t("kit.pickDateTime")}
        {...COLORS}
      />
      <RequiredProxy value={value} required={required} />
    </div>
  );
}

/** Time-of-day picker; value is "HH:mm" ("" when empty). */
export function TimeField({ value, onChange, required, disabled, placeholder, className, style }: Props) {
  const { t, calendarType } = useCalendar();
  return (
    <div className={`inp dtp ${className ?? ""}`} style={style}>
      <TimePicker
        calendarType={calendarType}
        exportType="timeStamp"
        value={timeToMs(value)}
        onChange={(v) => {
          const ms = toMs(v);
          if (ms === null) return onChange("");
          const d = new Date(ms);
          onChange(`${p2(d.getHours())}:${p2(d.getMinutes())}`);
        }}
        disabled={disabled}
        placeholder={placeholder ?? t("kit.pickTime")}
        {...COLORS}
      />
      <RequiredProxy value={value} required={required} />
    </div>
  );
}
