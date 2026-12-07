"use client";

import Link from "next/link";
import {usePathname} from "next/navigation";

import {classModeKeys} from "@components/site/levels";
import {Bar, Icon, Lvl, cx} from "@components/ui/kit";
import type {MessageKey} from "@lib/i18n/messages";
import {useI18n} from "@lib/i18n/useI18n";
import {useOpenLiveSession} from "@lib/liveSession";
import {useApi} from "@lib/useApi";
import {hasStaffAccess} from "@lib/utils";
import type {ClassSlot} from "@models/redesign";
import {useAppSelector} from "@store/index";

export type ClassTab =
  | "learn"
  | "modules"
  | "assignments"
  | "quizzes"
  | "gradebook"
  | "attendance-report"
  | "enrollments";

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
  deliveryMode?: string;
  format?: string;
};
type ScheduleRow = {
  dayOfWeek: number | string;
  startTime: string;
  endTime: string;
};

const DOW: Record<string, number> = {
  Sunday: 0,
  Monday: 1,
  Tuesday: 2,
  Wednesday: 3,
  Thursday: 4,
  Friday: 5,
  Saturday: 6,
};

export function scheduleToSlots(rows: ScheduleRow[] | undefined): ClassSlot[] {
  return (rows ?? []).map((r) => ({
    dayOfWeek:
      typeof r.dayOfWeek === "number" ? r.dayOfWeek : (DOW[r.dayOfWeek] ?? 0),
    start: String(r.startTime).slice(0, 5),
    end: String(r.endTime).slice(0, 5),
  }));
}

/** Class workspace header — the same tabs on every class page (students get learn / homework / quizzes). */
export default function ClassHead({
  classId,
  active,
}: {
  classId: number;
  active: ClassTab;
}) {
  const {t, fmtSlots} = useI18n();
  const pathname = usePathname();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const {data: cls} = useApi<ClassInfo>(`Classes/${classId}`, {
    id: `class-${classId}`,
  });
  const {data: schedules} = useApi<ScheduleRow[]>(
    `Classes/${classId}/schedules`,
    {id: `class-sched-${classId}`},
  );
  const {open, busy} = useOpenLiveSession();

  const base = `/dashboard/classes/${classId}`;
  const student = role === "Student";
  const tabs: Array<[ClassTab, MessageKey]> = student
    ? [
        ["learn", "classHead.learn"],
        ["assignments", "classHead.assignments"],
        ["quizzes", "classHead.quizzes"],
      ]
    : [
        ["modules", "classHead.modules"],
        ["assignments", "classHead.assignments"],
        ["quizzes", "classHead.quizzes"],
        ["gradebook", "classHead.gradebook"],
        ["attendance-report", "classHead.attendance"],
        ...(staff || role === "Teacher"
          ? ([["enrollments", "classHead.enrollments"]] as Array<
              [ClassTab, MessageKey]
            >)
          : []),
      ];
  const fill = cls
    ? Math.round((cls.enrollmentCount / Math.max(1, cls.capacity)) * 100)
    : 0;
  const when = fmtSlots(scheduleToSlots(schedules));

  return (
    <section className="card chead">
      <div className="ch-top">
        <Lvl level={cls?.level} large />
        <div
          className="flex flex-col flex-1 gap-3 min-w-0"
          style={{gap: 0, minWidth: 200}}
        >
          <div className="h3">{cls?.title ?? "…"}</div>
          <div className="sm mut">
            {[
              cls?.courseName,
              cls?.teacherName,
              when || null,
              cls?.termName,
              ...(cls ? classModeKeys(cls).map((k) => t(k)) : []),
            ]
              .filter(Boolean)
              .join(" · ")}
          </div>
        </div>
        {student ? null : (
          <div className="flex flex-col gap-1" style={{minWidth: 150}}>
            <div className="flex justify-between items-center gap-3 xs mut">
              <span>{t("classHead.capacity")}</span>
              <b className="tabular-nums" style={{color: "var(--ink)"}}>
                {t("classHead.ofCapacity", {
                  count: cls?.enrollmentCount ?? 0,
                  capacity: cls?.capacity ?? 0,
                })}
              </b>
            </div>
            <Bar value={fill} tone={fill >= 100 ? "warn" : ""} />
          </div>
        )}
        {staff ? (
          active !== "enrollments" ? (
            <Link className="btn pri" href={`${base}/enrollments`}>
              <Icon name="plus" />
              {t("classHead.enroll")}
            </Link>
          ) : null
        ) : student || cls?.deliveryMode === "InPerson" ? null : (
          <button
            type="button"
            className="btn pri"
            disabled={busy === classId}
            onClick={() => void open(classId)}
          >
            <Icon name="video" />
            {t("classHead.startOnline")}
          </button>
        )}
      </div>
      <nav className="tabs" aria-label={t("classHead.tabs")}>
        {tabs.map(([key, label]) => {
          const href = `${base}/${key}`;
          const on = key === active || pathname.startsWith(`${href}/`);
          return (
            <Link
              key={key}
              href={href}
              className={cx(on && "on")}
              aria-current={on ? "page" : undefined}
            >
              {t(label)}
            </Link>
          );
        })}
      </nav>
    </section>
  );
}
