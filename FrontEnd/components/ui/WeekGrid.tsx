"use client";

import Link from "next/link";
import type { ReactNode } from "react";

import { cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";

export type WeekEvent = {
  key: string | number;
  /** Saturday-first day index 0..6 */
  day: number;
  /** Decimal hours, e.g. 18.5 */
  start: number;
  end: number;
  title: string;
  line?: ReactNode;
  extra?: ReactNode;
  tone?: "a" | "b" | "c" | "live";
  full?: boolean;
  selected?: boolean;
  href?: string;
  onClick?: () => void;
  label?: string;
};

const PX = 56;

/** Hours as "HH:MM" in Latin digits; show it through the locale's digits(). */
export const clockHM = (h: number) => `${String(Math.floor(h)).padStart(2, "0")}:${String(Math.round((h % 1) * 60)).padStart(2, "0")}`;

/** Saturday-first week grid (desktop/tablet). Phones use an agenda list instead. */
export default function WeekGrid({
  days,
  todayIndex,
  events,
  label,
}: {
  /** Seven date labels (e.g. "۲۵ مهر"), Saturday first. */
  days: string[];
  todayIndex?: number | null;
  events: WeekEvent[];
  label?: string;
}) {
  const { t, weekdays, digits } = useI18n();
  const minH = Math.min(9, ...events.map((e) => Math.floor(e.start)));
  const maxH = Math.max(21, ...events.map((e) => Math.ceil(e.end)));
  const h0 = Math.max(0, minH);
  const h1 = Math.min(24, maxH);
  const height = (h1 - h0) * PX;

  return (
    <div className="week" role="grid" aria-label={label ?? t("kit.weekGrid")}>
      <div className="wh" />
      {weekdays.map((d, i) => (
        <div key={d} className={cx("wh", todayIndex === i && "today")} role="columnheader">
          {d}
          <small>{days[i]}</small>
        </div>
      ))}
      <div style={{ height, position: "relative" }}>
        {Array.from({ length: h1 - h0 }, (_, i) => (
          <div key={i} className="wt" style={{ position: "absolute", top: i * PX, insetInline: 0, border: 0 }}>
            {digits(clockHM(h0 + i))}
          </div>
        ))}
      </div>
      {weekdays.map((_, d) => (
        <div key={d} className="wc" style={{ height }} role="gridcell">
          {events
            .filter((e) => e.day === d)
            .map((e) => {
              const style = { top: (e.start - h0) * PX + 3, height: Math.max(26, (e.end - e.start) * PX - 6) };
              const cls = cx("ev", e.tone && e.tone !== "a" && e.tone, e.full && "full", e.selected && "sel");
              const body = (
                <>
                  <b>{e.title}</b>
                  {e.line ? <span className="tabular-nums">{e.line}</span> : null}
                  {e.end - e.start > 1 && e.extra ? (
                    <>
                      <br />
                      <span className="mut">{e.extra}</span>
                    </>
                  ) : null}
                </>
              );
              return e.href ? (
                <Link key={e.key} href={e.href} className={cls} style={style} aria-label={e.label}>
                  {body}
                </Link>
              ) : (
                <button key={e.key} type="button" className={cls} style={style} onClick={e.onClick} aria-label={e.label}>
                  {body}
                </button>
              );
            })}
        </div>
      ))}
    </div>
  );
}

/** Saturday 00:00 (local) of the week containing d. */
export function weekStart(d: Date): Date {
  const x = new Date(d.getFullYear(), d.getMonth(), d.getDate());
  const idx = (x.getDay() + 1) % 7;
  x.setDate(x.getDate() - idx);
  return x;
}

export function addDays(d: Date, n: number): Date {
  const x = new Date(d);
  x.setDate(x.getDate() + n);
  return x;
}

export function ymd(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

export function levelTone(level?: string | null): "a" | "b" | "c" {
  if (/^B/.test(level ?? "")) return "b";
  if (/^C/.test(level ?? "")) return "c";
  return "a";
}
