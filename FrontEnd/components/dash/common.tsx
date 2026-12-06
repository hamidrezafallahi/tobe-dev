"use client";

import type { ReactNode } from "react";

import { useI18n } from "@lib/i18n/useI18n";

/** Greeting header used on every role's home. */
export function Greet({ name, line, actions }: { name?: string | null; line: ReactNode; actions?: ReactNode }) {
  const first = (name ?? "").trim().split(/\s+/)[0];
  const { t } = useI18n();
  const h = new Date().getHours();
  const hello = h < 12 ? t("greet.morning") : h < 17 ? t("greet.day") : t("greet.evening");
  return (
    <div className="phd">
      <div className="flex flex-col gap-1 min-w-0 flex-1" style={{ minWidth: "min(100%,300px)" }}>
        <h1 className="h1">
          {first ? t("greet.withName", { greeting: hello, name: first }) : hello}
        </h1>
        <p className="mut">{line}</p>
      </div>
      {actions ? <div className="acts">{actions}</div> : null}
    </div>
  );
}

export type MyClass = {
  id: number;
  title: string;
  level?: string;
  courseName?: string | null;
  teacherName?: string;
  enrollmentCount?: number;
  capacity?: number;
  isLive?: boolean;
  sessionId?: number | null;
  termId?: number;
  termName?: string;
  deliveryMode?: string;
  format?: string;
};

/** "1|18:00|19:30" → ClassSlot */
export function parseSlot(s: string) {
  const [d, start, end] = s.split("|");
  return { dayOfWeek: Number(d), start, end };
}

export function windowUtc(daysBack: number, daysAhead: number) {
  const from = new Date();
  from.setHours(0, 0, 0, 0);
  from.setDate(from.getDate() - daysBack);
  const to = new Date(from);
  to.setDate(to.getDate() + daysBack + daysAhead);
  return { fromUtc: from.toISOString(), toUtc: to.toISOString() };
}
