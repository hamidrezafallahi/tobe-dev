"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useState } from "react";

import { classModeKeys } from "@components/site/levels";
import { Bar, Money, cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import type { PublicCourseClassFull } from "@models/redesign";

export default function EnrollCard({
  course,
  classes,
}: {
  course: { id: number; levelCode: string; feeAmount: number | null; feeCurrency: string | null; sessionCount: number | null };
  classes: PublicCourseClassFull[];
}) {
  const { t, fmtSlots } = useI18n();
  const firstOpen = classes.find((c) => c.seatsLeft > 0) ?? classes[0];
  const [pick, setPick] = useState<number | null>(firstOpen?.id ?? null);
  const picked = classes.find((c) => c.id === pick);
  const href = `/placement-request?courseId=${course.id}${pick ? `&classId=${pick}` : ""}&level=${encodeURIComponent(course.levelCode)}`;

  return (
    <div className="card raise flex flex-col gap-4">
      <div className="flex items-center gap-3 justify-between">
        <span className="price" style={{ fontSize: 22 }}>
          {course.feeAmount != null ? <Money amount={course.feeAmount} currency={course.feeCurrency} /> : t("enrollCard.feeContact")}
        </span>
        {course.sessionCount ? <span className="xs mut">{t("enrollCard.wholeCourse", { count: course.sessionCount })}</span> : null}
      </div>
      {classes.length > 0 ? (
        <div className="flex flex-col gap-2" role="radiogroup" aria-label={t("enrollCard.openClasses")}>
          <b className="sm">{t("enrollCard.openClasses")}</b>
          <ResponsiveList>{classes.map((k) => {
            const low = k.seatsLeft < 3;
            const full = k.seatsLeft <= 0;
            return (
              <button
                key={k.id}
                type="button"
                role="radio"
                aria-checked={pick === k.id}
                disabled={full}
                className={cx("opt-c", pick === k.id && "on")}
                style={{ alignItems: "flex-start", opacity: full ? 0.6 : 1 }}
                onClick={() => setPick(k.id)}
              >
                <span className="rad" style={{ marginTop: 3 }} />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                  <b className="sm">
                    {k.title}
                    {k.teacherName ? ` · ${k.teacherName}` : ""}
                  </b>
                  {k.slots?.length ? <span className="xs mut tabular-nums">{fmtSlots(k.slots)}</span> : <span className="xs mut">{k.termName}</span>}
                  {classModeKeys(k).length ? <span className="xs mut">{classModeKeys(k).map((m) => t(m)).join(" · ")}</span> : null}
                  <span className="flex items-center gap-2 xs" style={{ marginTop: 6 }}>
                    <Bar value={((k.capacity - k.seatsLeft) / Math.max(1, k.capacity)) * 100} tone={low ? "warn" : ""} />
                    <span style={{ whiteSpace: "nowrap", color: low ? "var(--warn)" : "var(--muted)" }}>{full ? t("enrollCard.full") : t("enrollCard.seatsLeft", { count: k.seatsLeft })}</span>
                  </span>
                </span>
              </button>
            );
          })}</ResponsiveList>
        </div>
      ) : (
        <p className="sm mut">{t("enrollCard.noOpen")}</p>
      )}
      <Link className="btn pri lg block" href={href}>
        {picked ? t("enrollCard.requestThis") : t("enrollCard.request")}
      </Link>
      <p className="xs mut" style={{ textAlign: "center" }}>
        {t("enrollCard.after")}
      </p>
    </div>
  );
}
