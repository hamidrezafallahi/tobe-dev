"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useState, type FormEvent } from "react";

import { Greet, parseSlot } from "@components/dash/common";
import { classModeKeys } from "@components/site/levels";
import { Bar, Empty, Field, Icon, LoadingCards, Lvl, Pill, ErrorNote, type IconName } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useOpenLiveSession } from "@lib/liveSession";
import { useAction, useApi } from "@lib/useApi";
import type { TeacherDashboard, TeacherSession } from "@models/redesign";
import { useAppSelector } from "@store/index";

const TODO: Record<string, [IconName, "" | "warn" | "navy"]> = {
  grade: ["inbox", "warn"],
  attendance: ["checkC", ""],
  quiz: ["quiz", "navy"],
};

function todoHref(item: TeacherDashboard["todo"][number]) {
  if (item.kind === "grade") return item.targetId ? `/dashboard/classes/${item.classId}/assignments/${item.targetId}/grade` : `/dashboard/classes/${item.classId}/assignments`;
  if (item.kind === "attendance") return item.targetId ? `/dashboard/attendance/${item.targetId}` : `/dashboard/classes/${item.classId}/attendance-report`;
  if (item.kind === "quiz") return `/dashboard/classes/${item.classId}/quizzes`;
  return `/dashboard/classes/${item.classId}/modules`;
}

/** Over: its time has passed, or the teacher already ended it (the session id stays on the occurrence). */
function isOver(s: TeacherSession) {
  return !s.isLive && (Boolean(s.liveSessionId) || new Date(s.endsAtUtc).getTime() < Date.now());
}

function minutesTo(iso: string) {
  return Math.round((new Date(iso).getTime() - Date.now()) / 60_000);
}

export default function TeacherHome() {
  const { t, num, pct, fmtSlots, fmtTime, fmtTimeRange, fmtIntl, timeLeft } = useI18n();
  const user = useAppSelector((s) => s.auth.user);
  const { data, isLoading, error, refetch } = useApi<TeacherDashboard>("TeacherDashboard", { id: "teacher-dash" });
  const { open, busy } = useOpenLiveSession();
  const { run, busy: posting } = useAction();
  const [classId, setClassId] = useState("");
  // Null until the teacher edits it, so the default follows the interface language.
  const [title, setTitle] = useState<string | null>(null);
  const [body, setBody] = useState("");

  if (isLoading) return <LoadingCards n={4} />;
  if (error || !data) return <ErrorNote text={error} onRetry={() => void refetch()} />;

  const next = data.next ?? data.today.find((s) => !isOver(s)) ?? null;
  const others = data.today.filter((s) => s.occurrenceId !== next?.occurrenceId);
  const mins = next ? minutesTo(next.startsAtUtc) : null;
  const line = data.today.length
    ? next && mins != null && mins > 0 && mins < 180
      ? t("teacherHome.todaySessionsSoon", { count: data.today.length, mins })
      : t("teacherHome.todaySessions", { count: data.today.length })
    : next
      ? t("teacherHome.nextIn", { left: timeLeft(next.startsAtUtc) })
      : t("teacherHome.noneToday");

  async function publish(e: FormEvent) {
    e.preventDefault();
    if (!classId || !body.trim()) return;
    const r = await run("Announcements", "POST", { classId: Number(classId), title: (title ?? t("teacherHome.defaultTitle")).trim(), body: body.trim() }, t("teacherHome.published"));
    if (r.ok) {
      setBody("");
      setTitle(null);
    }
  }

  const sessionCta = (s: TeacherSession, primary: boolean) =>
    s.deliveryMode === "InPerson" ? (
      <Link className={primary ? "btn pri" : "btn sec sm"} href={`/dashboard/attendance/${s.occurrenceId}`}>
        <Icon name="checkC" size={primary ? undefined : "s"} />
        {t("teacherHome.takeAttendance")}
      </Link>
    ) : s.isLive && s.liveSessionId ? (
      <Link className={primary ? "btn pri" : "btn sec sm"} href={`/classroom/${s.liveSessionId}`}>
        <Icon name="video" size={primary ? undefined : "s"} />
        {t("teacherHome.join")}
      </Link>
    ) : (
      <button type="button" className={primary ? "btn pri" : "btn sec sm"} disabled={busy === s.classId} onClick={() => void open(s.classId, s.occurrenceId)}>
        <Icon name="video" size={primary ? undefined : "s"} />
        {t("teacherHome.start")}
      </button>
    );

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "380px" }}>
        <section className="card flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <b className="h3">{next && new Date(next.startsAtUtc).toDateString() !== new Date().toDateString() ? t("teacherHome.nextSession") : t("teacherHome.today")}</b>
            <span className="xs mut">{fmtIntl(new Date(), { weekday: "long", day: "numeric", month: "long" })}</span>
          </div>
          {next ? (
            <div className="card navy flex flex-col gap-4" style={{ padding: 20 }}>
              <div className="flex items-center justify-between flex-wrap gap-2">
                <div className="flex items-center gap-2">
                  {next.isLive ? (
                    <Pill tone="live" dot>
                      {t("teacherHome.live")}
                    </Pill>
                  ) : mins != null && mins > 0 ? (
                    <Pill tone="teal">{mins < 120 ? t("teacherHome.minsToStart", { count: mins }) : timeLeft(next.startsAtUtc)}</Pill>
                  ) : (
                    <Pill tone="warn">{t("teacherHome.startTime")}</Pill>
                  )}
                  <Lvl level={next.level} />
                  {next.deliveryMode === "InPerson" ? <Pill tone="out">{t("modes.InPerson")}</Pill> : null}
                  {next.isMakeup ? <Pill tone="out">{t("teacherHome.makeup")}</Pill> : null}
                </div>
                <span className="sm" style={{ color: "#9DB0C2" }}>
                  {fmtTimeRange(next.startsAtUtc, next.endsAtUtc)}
                </span>
              </div>
              <b className="h2">
                {t("teacherHome.sessionOf", { title: next.classTitle, n: next.sequenceNo })}
                {next.totalSessions ? t("teacherHome.ofTotal", { count: next.totalSessions }) : ""}
              </b>
              <span className="sm">
                {next.topic ? (
                  <>
                    {t("teacherHome.topic")} <span className="lat">{next.topic}</span> ·{" "}
                  </>
                ) : null}
                {t("teacherHome.students", { count: next.studentCount })}
                {next.waitlistCount ? t("teacherHome.waitlist", { count: next.waitlistCount }) : ""}
              </span>
              <div className="flex items-center flex-wrap gap-2 m-col">
                {sessionCta(next, true)}
                <Link className="btn onnavy" href={`/dashboard/classes/${next.classId}/modules`}>
                  {t("teacherHome.materials")}
                </Link>
              </div>
            </div>
          ) : (
            <Empty icon="cal" title={t("teacherHome.noneAheadT")} text={t("teacherHome.noneAheadS")} action={<Link className="btn sec" href="/dashboard/calendar">{t("teacherHome.calendar")}</Link>} />
          )}
          <ResponsiveList>{others.map((s) => {
            const past = isOver(s);
            return (
              <div key={s.occurrenceId} className="flex items-center gap-4 flex-wrap" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                <span className="flex flex-col gap-3" style={{ minWidth: 52, gap: 0 }}>
                  <b className="tabular-nums">{fmtTime(s.startsAtUtc)}</b>
                  <span className="xs mut">{s.isLive ? t("teacherHome.live") : past ? t("teacherHome.held") : t("teacherHome.ahead")}</span>
                </span>
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">
                    {t("teacherHome.sessionOf", { title: s.classTitle, n: s.sequenceNo })}
                  </b>
                  <span className="xs mut">{s.attendancePending ? t(s.deliveryMode === "InPerson" ? "teacherHome.attendanceDue" : "teacherHome.attendanceReady") : t("teacherHome.students", { count: s.studentCount })}</span>
                </span>
                {past && s.attendancePending ? (
                  <Link className="btn sec sm" href={`/dashboard/attendance/${s.occurrenceId}`}>
                    {t("teacherHome.confirmAttendance")}
                  </Link>
                ) : !past ? (
                  sessionCta(s, false)
                ) : null}
              </div>
            );
          })}</ResponsiveList>
        </section>

        <section className="card flex flex-col gap-4">
          <b className="h3">{t("teacherHome.todo")}</b>
          {data.todo.length ? (
            data.todo.map((item, i) => {
              const [icon, tone] = TODO[item.kind] ?? ["note", ""];
              return (
                <Link key={`${item.kind}-${item.classId}-${item.targetId ?? i}`} className="flex items-center gap-4" href={todoHref(item)} style={{ padding: 12, borderRadius: 12, border: "1px solid var(--line-2)" }}>
                  <span className={`ico ${tone}`}>
                    <Icon name={icon} size="s" />
                  </span>
                  <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                    <b className="sm">{item.title}</b>
                    <span className="xs mut">{item.subtitle}</span>
                  </span>
                  <Icon name="chevL" size="s" />
                </Link>
              );
            })
          ) : (
            <div className="note ok">
              <Icon name="checkC" />
              <span className="sm">{t("teacherHome.allDone")}</span>
            </div>
          )}
        </section>
      </div>

      <section className="flex flex-col gap-4">
        <h2 className="h2">{t("teacherHome.myClasses")}</h2>
        {data.classes.length ? (
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
            <ResponsiveList>{data.classes.map((c) => {
              const fill = Math.round((c.activeCount / Math.max(1, c.capacity)) * 100);
              const att = c.avgAttendancePercent;
              return (
                <div key={c.classId} className="card flex flex-col gap-4">
                  <div className="flex items-center gap-2">
                    <Lvl level={c.level} />
                    <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                      <b>{c.courseName ?? c.title}</b>
                      <span className="xs mut">{[c.title, c.termName, ...classModeKeys(c).map((k) => t(k))].filter(Boolean).join(" · ")}</span>
                    </div>
                    {c.isLive && c.liveSessionId ? (
                      <Link className="pill live" href={`/classroom/${c.liveSessionId}`}>
                        <span className="dot" />
                        {t("teacherHome.live")}
                      </Link>
                    ) : null}
                  </div>
                  {c.slots.length ? (
                    <span className="sm mut flex items-center gap-1">
                      <Icon name="clock" size="s" />
                      {fmtSlots(c.slots.map(parseSlot))}
                    </span>
                  ) : null}
                  <div className="grid grid-cols-2 gap-[10px]">
                    <div className="flex flex-col gap-1">
                      <span className="xs mut">{t("teacherHome.capacity")}</span>
                      <span className="flex items-center gap-2">
                        <Bar value={fill} tone={fill >= 100 ? "warn" : ""} />
                        <b className="xs tabular-nums">
                          {num(c.activeCount)}/{num(c.capacity)}
                        </b>
                      </span>
                    </div>
                    <div className="flex flex-col gap-1">
                      <span className="xs mut">{t("teacherHome.avgAttendance")}</span>
                      <span className="flex items-center gap-2">
                        <Bar value={att ?? 0} tone={att != null && att < 85 ? "warn" : ""} />
                        <b className="xs tabular-nums">{att == null ? "—" : pct(Math.round(att))}</b>
                      </span>
                    </div>
                  </div>
                  <div className="flex items-center flex-wrap gap-1">
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/modules`}>
                      {t("teacherHome.modules")}
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/assignments`}>
                      {t("teacherHome.assignments")}
                      {c.ungradedCount ? <span className="pill warn" style={{ height: 18, paddingInline: 6, marginInlineStart: 4 }}>{num(c.ungradedCount)}</span> : null}
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/gradebook`}>
                      {t("teacherHome.gradebook")}
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/attendance-report`}>
                      {t("teacherHome.attendance")}
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/survey`}>
                      {t("surveys.results")}
                    </Link>
                  </div>
                </div>
              );
            })}</ResponsiveList>
          </div>
        ) : (
          <Empty icon="grid" title={t("teacherHome.noClassesT")} text={t("teacherHome.noClassesS")} />
        )}
      </section>

      {data.classes.length ? (
        <form className="card flex flex-col gap-4" style={{ maxWidth: 760 }} onSubmit={(e) => void publish(e)}>
          <b className="h3">{t("teacherHome.announce")}</b>
          <div className="flex items-center flex-wrap gap-4" style={{ alignItems: "flex-end" }}>
            <div style={{ flex: "1 1 180px" }}>
              <Field label={t("teacherHome.class")}>
                <select className="inp" value={classId} onChange={(e) => setClassId(e.target.value)} required>
                  <option value="">{t("teacherHome.pickClass")}</option>
                  {data.classes.map((c) => (
                    <option key={c.classId} value={c.classId}>
                      {c.title}
                    </option>
                  ))}
                </select>
              </Field>
            </div>
            <div style={{ flex: "1 1 180px" }}>
              <Field label={t("teacherHome.announceTitle")}>
                <input className="inp" value={title ?? t("teacherHome.defaultTitle")} onChange={(e) => setTitle(e.target.value)} maxLength={120} />
              </Field>
            </div>
            <div style={{ flex: "3 1 260px" }}>
              <Field label={t("teacherHome.text")}>
                <input className="inp" value={body} onChange={(e) => setBody(e.target.value)} maxLength={1000} placeholder={t("teacherHome.textPlaceholder")} required />
              </Field>
            </div>
          </div>
          <div>
            <button type="submit" className="btn pri" disabled={posting || !classId || !body.trim()}>
              {t("teacherHome.publish")}
            </button>
          </div>
        </form>
      ) : null}
    </>
  );
}
