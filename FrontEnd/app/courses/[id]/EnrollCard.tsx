"use client";

import Link from "next/link";
import { useState } from "react";

import { Bar, Money, cx } from "@components/ui/kit";
import { fa, slotsFa } from "@lib/fa";
import type { PublicCourseClassFull } from "@models/redesign";

export default function EnrollCard({
  course,
  classes,
}: {
  course: { id: number; levelCode: string; feeAmount: number | null; feeCurrency: string | null; sessionCount: number | null };
  classes: PublicCourseClassFull[];
}) {
  const firstOpen = classes.find((c) => c.seatsLeft > 0) ?? classes[0];
  const [pick, setPick] = useState<number | null>(firstOpen?.id ?? null);
  const picked = classes.find((c) => c.id === pick);
  const href = `/placement-request?courseId=${course.id}${pick ? `&classId=${pick}` : ""}&level=${encodeURIComponent(course.levelCode)}`;

  return (
    <div className="card raise col gap-m">
      <div className="row between">
        <span className="price" style={{ fontSize: 22 }}>
          {course.feeAmount != null ? <Money amount={course.feeAmount} currency={course.feeCurrency} /> : "شهریه: تماس بگیرید"}
        </span>
        {course.sessionCount ? <span className="xs mut">کل دوره · {fa(course.sessionCount)} جلسه</span> : null}
      </div>
      {classes.length > 0 ? (
        <div className="col gap-s" role="radiogroup" aria-label="کلاس‌های در حال ثبت‌نام">
          <b className="sm">کلاس‌های در حال ثبت‌نام</b>
          {classes.map((k) => {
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
                <span className="col grow" style={{ gap: 2 }}>
                  <b className="sm">
                    {k.title}
                    {k.teacherName ? ` · ${k.teacherName}` : ""}
                  </b>
                  {k.slots?.length ? <span className="xs mut num">{slotsFa(k.slots)}</span> : <span className="xs mut">{k.termName}</span>}
                  <span className="row gap-s xs" style={{ marginTop: 6 }}>
                    <Bar value={((k.capacity - k.seatsLeft) / Math.max(1, k.capacity)) * 100} tone={low ? "warn" : ""} />
                    <span style={{ whiteSpace: "nowrap", color: low ? "var(--warn)" : "var(--muted)" }}>{full ? "تکمیل" : `${fa(k.seatsLeft)} جای خالی`}</span>
                  </span>
                </span>
              </button>
            );
          })}
        </div>
      ) : (
        <p className="sm mut">فعلاً کلاس بازی برای این دوره نیست. درخواست بدهید تا با باز شدن کلاس تازه با شما تماس بگیریم.</p>
      )}
      <Link className="btn pri lg block" href={href}>
        {picked ? "درخواست ثبت‌نام در این کلاس" : "درخواست ثبت‌نام"}
      </Link>
      <p className="xs mut" style={{ textAlign: "center" }}>
        بعد از درخواست، پذیرش برای تأیید سطح و صدور فاکتور تماس می‌گیرد.
      </p>
    </div>
  );
}
