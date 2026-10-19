"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import { Bar, Icon, Lvl, cx } from "@components/ui/kit";
import { fa, slotsFa } from "@lib/fa";
import { useOpenLiveSession } from "@lib/liveSession";
import { useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { ClassSlot } from "@models/redesign";
import { useAppSelector } from "@store/index";

export type ClassTab = "learn" | "modules" | "assignments" | "quizzes" | "gradebook" | "attendance-report" | "enrollments";

type ClassInfo = {
  id: number;
  title: string;
  level: string;
  capacity: number;
  teacherUserId?: number | null;
  teacherName?: string | null;
  enrollmentCount: number;
  termName?: string | null;
  courseName?: string | null;
};
type ScheduleRow = { dayOfWeek: number | string; startTime: string; endTime: string };

const DOW: Record<string, number> = { Sunday: 0, Monday: 1, Tuesday: 2, Wednesday: 3, Thursday: 4, Friday: 5, Saturday: 6 };

export function scheduleToSlots(rows: ScheduleRow[] | undefined): ClassSlot[] {
  return (rows ?? []).map((r) => ({
    dayOfWeek: typeof r.dayOfWeek === "number" ? r.dayOfWeek : DOW[r.dayOfWeek] ?? 0,
    start: String(r.startTime).slice(0, 5),
    end: String(r.endTime).slice(0, 5),
  }));
}

/** Class workspace header — the same tabs on every class page (students get learn / homework / quizzes). */
export default function ClassHead({ classId, active }: { classId: number; active: ClassTab }) {
  const pathname = usePathname();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const { data: cls } = useApi<ClassInfo>(`Classes/${classId}`, { id: `class-${classId}` });
  const { data: schedules } = useApi<ScheduleRow[]>(`Classes/${classId}/schedules`, { id: `class-sched-${classId}` });
  const { open, busy } = useOpenLiveSession();

  const base = `/dashboard/classes/${classId}`;
  const student = role === "Student";
  const tabs: Array<[ClassTab, string]> = student
    ? [
        ["learn", "مسیر یادگیری"],
        ["assignments", "تکالیف"],
        ["quizzes", "آزمون‌ها"],
      ]
    : [
    ["modules", "ماژول‌ها"],
    ["assignments", "تکالیف"],
    ["quizzes", "آزمون‌ها"],
    ["gradebook", "دفتر نمره"],
    ["attendance-report", "حضور و غیاب"],
    ...(staff || role === "Teacher" ? ([["enrollments", "ثبت‌نام‌ها"]] as Array<[ClassTab, string]>) : []),
      ];
  const fill = cls ? Math.round((cls.enrollmentCount / Math.max(1, cls.capacity)) * 100) : 0;
  const when = slotsFa(scheduleToSlots(schedules));

  return (
    <section className="card chead">
      <div className="ch-top">
        <Lvl level={cls?.level} large />
        <div className="col grow" style={{ gap: 0, minWidth: 200 }}>
          <div className="h3">{cls?.title ?? "…"}</div>
          <div className="sm mut">
            {[cls?.courseName, cls?.teacherName, when || null, cls?.termName].filter(Boolean).join(" · ")}
          </div>
        </div>
        {student ? null : (
        <div className="col gap-xs" style={{ minWidth: 150 }}>
          <div className="row between xs mut">
            <span>ظرفیت</span>
            <b className="num" style={{ color: "var(--ink)" }}>
              {fa(cls?.enrollmentCount ?? 0)} از {fa(cls?.capacity ?? 0)}
            </b>
          </div>
          <Bar value={fill} tone={fill >= 100 ? "warn" : ""} />
        </div>
        )}
        {staff ? (
          <Link className="btn pri" href={`${base}/enrollments`}>
            <Icon name="plus" />
            ثبت‌نام زبان‌آموز
          </Link>
        ) : student ? null : (
          <button type="button" className="btn pri" disabled={busy === classId} onClick={() => void open(classId)}>
            <Icon name="video" />
            شروع کلاس آنلاین
          </button>
        )}
      </div>
      <nav className="tabs" aria-label="بخش‌های کلاس">
        {tabs.map(([key, label]) => {
          const href = `${base}/${key}`;
          const on = key === active || pathname.startsWith(`${href}/`);
          return (
            <Link key={key} href={href} className={cx(on && "on")} aria-current={on ? "page" : undefined}>
              {label}
            </Link>
          );
        })}
      </nav>
    </section>
  );
}
