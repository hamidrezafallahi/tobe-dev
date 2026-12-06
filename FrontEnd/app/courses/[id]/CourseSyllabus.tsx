"use client";

import { useState } from "react";

import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";

/** Syllabus as an accordion by unit (catalog syllabus summary, one unit per line). */
export default function CourseSyllabus({ units, sessionCount }: { units: Array<{ title: string; detail?: string }>; sessionCount: number | null }) {
  const { t } = useI18n();
  const [open, setOpen] = useState<number | null>(0);
  const perUnit = sessionCount && units.length ? Math.max(1, Math.round(sessionCount / units.length)) : null;
  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center gap-3 justify-between">
        <h2 className="h2">{t("coursePage.syllabus")}</h2>
        <span className="sm mut">
          {t("coursePage.units", { count: units.length })}
          {perUnit ? t("coursePage.perUnit", { count: perUnit }) : ""}
        </span>
      </div>
      <div className="acc card" style={{ paddingBlock: 4 }}>
        {units.map((u, i) => {
          const isOpen = open === i;
          return (
            <div key={`${u.title}-${i}`}>
              <button type="button" className="acc-h" aria-expanded={isOpen} onClick={() => setOpen(isOpen ? null : i)}>
                <span className="lat" style={{ color: "var(--faint)", fontSize: 15 }}>
                  {String(i + 1).padStart(2, "0")}
                </span>
                <span className="min-w-0 flex-1" style={{ textAlign: "start" }}>
                  {u.title}
                </span>
                <Icon name={isOpen ? "chevU" : "chevD"} size="s" />
              </button>
              {isOpen && u.detail ? <div className="acc-b">{u.detail}</div> : null}
            </div>
          );
        })}
      </div>
    </div>
  );
}
