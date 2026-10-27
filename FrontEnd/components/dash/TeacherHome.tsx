"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { Greet, parseSlot } from "@components/dash/common";
import { Bar, Empty, Field, Icon, LoadingCards, Lvl, Pill, ErrorNote, type IconName } from "@components/ui/kit";
import { fa, leftFa, pct, slotsFa, timeFa, timeRangeFa } from "@lib/fa";
import { useOpenLiveSession } from "@lib/liveSession";
import { useAction, useApi } from "@lib/useApi";
import type { TeacherDashboard, TeacherSession } from "@models/redesign";
import { useAppSelector } from "@store/index";

const TODO: Record<string, [IconName, "" | "warn" | "navy"]> = {
  grade: ["inbox", "warn"],
  attendance: ["checkC", ""],
  quiz: ["quiz", "navy"],
};

function todoHref(t: TeacherDashboard["todo"][number]) {
  if (t.kind === "grade") return t.targetId ? `/dashboard/classes/${t.classId}/assignments/${t.targetId}/grade` : `/dashboard/classes/${t.classId}/assignments`;
  if (t.kind === "attendance") return t.targetId ? `/dashboard/attendance/${t.targetId}` : `/dashboard/classes/${t.classId}/attendance-report`;
  if (t.kind === "quiz") return `/dashboard/classes/${t.classId}/quizzes`;
  return `/dashboard/classes/${t.classId}/modules`;
}

/** Over: its time has passed, or the teacher already ended it (the session id stays on the occurrence). */
function isOver(s: TeacherSession) {
  return !s.isLive && (Boolean(s.liveSessionId) || new Date(s.endsAtUtc).getTime() < Date.now());
}

function minutesTo(iso: string) {
  return Math.round((new Date(iso).getTime() - Date.now()) / 60_000);
}

export default function TeacherHome() {
  const user = useAppSelector((s) => s.auth.user);
  const { data, isLoading, error, refetch } = useApi<TeacherDashboard>("TeacherDashboard", { id: "teacher-dash" });
  const { open, busy } = useOpenLiveSession();
  const { run, busy: posting } = useAction();
  const [classId, setClassId] = useState("");
  const [body, setBody] = useState("");

  if (isLoading) return <LoadingCards n={4} />;
  if (error || !data) return <ErrorNote onRetry={() => void refetch()} />;

  const next = data.next ?? data.today.find((s) => !isOver(s)) ?? null;
  const others = data.today.filter((s) => s.occurrenceId !== next?.occurrenceId);
  const mins = next ? minutesTo(next.startsAtUtc) : null;
  const line = data.today.length
    ? `امروز ${fa(data.today.length)} جلسه دارید${next && mins != null && mins > 0 && mins < 180 ? `؛ جلسهٔ بعدی ${fa(mins)} دقیقهٔ دیگر شروع می‌شود` : ""}.`
    : next
      ? `جلسهٔ بعدی شما ${leftFa(next.startsAtUtc)} است.`
      : "امروز جلسه‌ای ندارید.";

  async function publish(e: FormEvent) {
    e.preventDefault();
    if (!classId || !body.trim()) return;
    const r = await run("Announcements", "POST", { classId: Number(classId), body: body.trim() }, "اعلان منتشر شد");
    if (r.ok) setBody("");
  }

  const sessionCta = (s: TeacherSession, primary: boolean) =>
    s.isLive && s.liveSessionId ? (
      <Link className={primary ? "btn pri" : "btn sec sm"} href={`/classroom/${s.liveSessionId}`}>
        <Icon name="video" size={primary ? undefined : "s"} />
        ورود به کلاس
      </Link>
    ) : (
      <button type="button" className={primary ? "btn pri" : "btn sec sm"} disabled={busy === s.classId} onClick={() => void open(s.classId, s.occurrenceId)}>
        <Icon name="video" size={primary ? undefined : "s"} />
        شروع کلاس آنلاین
      </button>
    );

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="split t-stack" style={{ ["--aside" as string]: "380px" }}>
        <section className="card col gap-m">
          <div className="row between">
            <b className="h3">{next && new Date(next.startsAtUtc).toDateString() !== new Date().toDateString() ? "جلسهٔ بعدی" : "امروز"}</b>
            <span className="xs mut">{new Intl.DateTimeFormat("fa-IR-u-ca-persian", { weekday: "long", day: "numeric", month: "long" }).format(new Date())}</span>
          </div>
          {next ? (
            <div className="card navy col gap-m" style={{ padding: 20 }}>
              <div className="row between wrap-r gap-s">
                <div className="row gap-s">
                  {next.isLive ? (
                    <Pill tone="live" dot>
                      زنده
                    </Pill>
                  ) : mins != null && mins > 0 ? (
                    <Pill tone="teal">{mins < 120 ? `${fa(mins)} دقیقه تا شروع` : leftFa(next.startsAtUtc)}</Pill>
                  ) : (
                    <Pill tone="warn">زمان شروع رسیده</Pill>
                  )}
                  <Lvl level={next.level} />
                  {next.isMakeup ? <Pill tone="out">جبرانی</Pill> : null}
                </div>
                <span className="sm" style={{ color: "#9DB0C2" }}>
                  {timeRangeFa(next.startsAtUtc, next.endsAtUtc)}
                </span>
              </div>
              <b className="h2">
                {next.classTitle} · جلسهٔ {fa(next.sequenceNo)}
                {next.totalSessions ? ` از ${fa(next.totalSessions)}` : ""}
              </b>
              <span className="sm">
                {next.topic ? (
                  <>
                    موضوع: <span className="lat">{next.topic}</span> ·{" "}
                  </>
                ) : null}
                {fa(next.studentCount)} زبان‌آموز
                {next.waitlistCount ? ` · ${fa(next.waitlistCount)} نفر در لیست انتظار` : ""}
              </span>
              <div className="row wrap-r gap-s m-col">
                {sessionCta(next, true)}
                <Link className="btn onnavy" href={`/dashboard/classes/${next.classId}/modules`}>
                  مواد و برنامهٔ جلسه
                </Link>
              </div>
            </div>
          ) : (
            <Empty icon="cal" title="جلسه‌ای در پیش ندارید" text="جلسه‌های کلاس‌ها از روی برنامهٔ هفتگی در تقویم ساخته می‌شوند." action={<Link className="btn sec" href="/dashboard/calendar">تقویم</Link>} />
          )}
          {others.map((s) => {
            const past = isOver(s);
            return (
              <div key={s.occurrenceId} className="row gap-m wrap-r" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                <span className="col" style={{ minWidth: 52, gap: 0 }}>
                  <b className="num">{timeFa(s.startsAtUtc)}</b>
                  <span className="xs mut">{s.isLive ? "زنده" : past ? "برگزار شد" : "در پیش"}</span>
                </span>
                <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">
                    {s.classTitle} · جلسهٔ {fa(s.sequenceNo)}
                  </b>
                  <span className="xs mut">{s.attendancePending ? "حضور: پیشنهاد سیستم آماده است" : `${fa(s.studentCount)} زبان‌آموز`}</span>
                </span>
                {past && s.attendancePending ? (
                  <Link className="btn sec sm" href={`/dashboard/attendance/${s.occurrenceId}`}>
                    تأیید حضور
                  </Link>
                ) : !past ? (
                  sessionCta(s, false)
                ) : null}
              </div>
            );
          })}
        </section>

        <section className="card col gap-m">
          <b className="h3">کارهای مانده</b>
          {data.todo.length ? (
            data.todo.map((t, i) => {
              const [icon, tone] = TODO[t.kind] ?? ["note", ""];
              return (
                <Link key={`${t.kind}-${t.classId}-${t.targetId ?? i}`} className="row gap-m" href={todoHref(t)} style={{ padding: 12, borderRadius: 12, border: "1px solid var(--line-2)" }}>
                  <span className={`ico ${tone}`}>
                    <Icon name={icon} size="s" />
                  </span>
                  <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                    <b className="sm">{t.title}</b>
                    <span className="xs mut">{t.subtitle}</span>
                  </span>
                  <Icon name="chevL" size="s" />
                </Link>
              );
            })
          ) : (
            <div className="note ok">
              <Icon name="checkC" />
              <span className="sm">همهٔ تصحیح‌ها و حضورها انجام شده است.</span>
            </div>
          )}
        </section>
      </div>

      <section className="col gap-m">
        <h2 className="h2">کلاس‌های من</h2>
        {data.classes.length ? (
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {data.classes.map((c) => {
              const fill = Math.round((c.activeCount / Math.max(1, c.capacity)) * 100);
              const att = c.avgAttendancePercent;
              return (
                <div key={c.classId} className="card col gap-m">
                  <div className="row gap-s">
                    <Lvl level={c.level} />
                    <div className="col grow" style={{ gap: 0, minWidth: 0 }}>
                      <b>{c.courseName ?? c.title}</b>
                      <span className="xs mut">{[c.title, c.termName].filter(Boolean).join(" · ")}</span>
                    </div>
                    {c.isLive && c.liveSessionId ? (
                      <Link className="pill live" href={`/classroom/${c.liveSessionId}`}>
                        <span className="dot" />
                        زنده
                      </Link>
                    ) : null}
                  </div>
                  {c.slots.length ? (
                    <span className="sm mut row gap-xs">
                      <Icon name="clock" size="s" />
                      {slotsFa(c.slots.map(parseSlot))}
                    </span>
                  ) : null}
                  <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 2, gap: 10 }}>
                    <div className="col gap-xs">
                      <span className="xs mut">ظرفیت</span>
                      <span className="row gap-s">
                        <Bar value={fill} tone={fill >= 100 ? "warn" : ""} />
                        <b className="xs num">
                          {fa(c.activeCount)}/{fa(c.capacity)}
                        </b>
                      </span>
                    </div>
                    <div className="col gap-xs">
                      <span className="xs mut">میانگین حضور</span>
                      <span className="row gap-s">
                        <Bar value={att ?? 0} tone={att != null && att < 85 ? "warn" : ""} />
                        <b className="xs num">{att == null ? "—" : pct(Math.round(att))}</b>
                      </span>
                    </div>
                  </div>
                  <div className="row wrap-r gap-xs">
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/modules`}>
                      ماژول‌ها
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/assignments`}>
                      تکالیف
                      {c.ungradedCount ? <span className="pill warn" style={{ height: 18, paddingInline: 6, marginInlineStart: 4 }}>{fa(c.ungradedCount)}</span> : null}
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/gradebook`}>
                      دفتر نمره
                    </Link>
                    <Link className="btn sec xs" href={`/dashboard/classes/${c.classId}/attendance-report`}>
                      حضور
                    </Link>
                  </div>
                </div>
              );
            })}
          </div>
        ) : (
          <Empty icon="grid" title="کلاسی به شما واگذار نشده است" text="پس از تخصیص کلاس توسط پذیرش، اینجا نمایش داده می‌شود." />
        )}
      </section>

      {data.classes.length ? (
        <form className="card col gap-m" style={{ maxWidth: 760 }} onSubmit={(e) => void publish(e)}>
          <b className="h3">اعلان به کلاس</b>
          <div className="row wrap-r gap-m" style={{ alignItems: "flex-end" }}>
            <div style={{ flex: "1 1 180px" }}>
              <Field label="کلاس">
                <select className="inp" value={classId} onChange={(e) => setClassId(e.target.value)} required>
                  <option value="">انتخاب کلاس</option>
                  {data.classes.map((c) => (
                    <option key={c.classId} value={c.classId}>
                      {c.title}
                    </option>
                  ))}
                </select>
              </Field>
            </div>
            <div style={{ flex: "3 1 260px" }}>
              <Field label="متن">
                <input className="inp" value={body} onChange={(e) => setBody(e.target.value)} maxLength={1000} placeholder="مثلاً جلسهٔ دوشنبه ساعت ۱۸:۳۰ شروع می‌شود" required />
              </Field>
            </div>
          </div>
          <div>
            <button type="submit" className="btn pri" disabled={posting || !classId || !body.trim()}>
              انتشار اعلان
            </button>
          </div>
        </form>
      ) : null}
    </>
  );
}
