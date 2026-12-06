"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo } from "react";

import { Greet, windowUtc, type MyClass } from "@components/dash/common";
import { Av, Avs, Bar, Donut, Empty, Icon, LoadingCards, Lvl, Money, Pill } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import type { ClassAnnouncementItem, HomeworkInbox, InvoiceItem, OccurrenceItem, StudentProgress, WaitlistEntryItem } from "@models/index";
import type { SessionLobby, WordBankStats } from "@models/redesign";
import { useAppSelector } from "@store/index";

const OPEN_INVOICE = new Set(["Issued", "PartiallyPaid", "Overdue"]);

const SESSION_TONES = {
  completed: "border-emerald-700 bg-emerald-700 text-white",
  cancelled: "border-red-700 bg-red-700 text-white",
  pending: "border-slate-300 bg-white text-slate-800",
};

function sessionTone(session: OccurrenceItem) {
  if (session.status === "Cancelled") return "cancelled";
  // The API keeps the linked occurrence in Live status after its room closes.
  if (session.status === "Completed" || (session.status === "Live" && session.isLive === false)) {
    return "completed";
  }
  return "pending";
}

/** Over: its time has passed, or the teacher already ended it (the session id stays on the occurrence). */
function isOver(o: OccurrenceItem) {
  return !o.isLive && (Boolean(o.liveSessionId) || new Date(o.endsAtUtc).getTime() < Date.now());
}

function isToday(iso: string) {
  return new Date(iso).toDateString() === new Date().toDateString();
}

export default function StudentHome() {
  const { t, num, pct, ago, fmtDayDate, fmtIntl, timeLeft, relDay, fmtTime, fmtTimeRange } = useI18n();
  const user = useAppSelector((s) => s.auth.user);
  const { fromUtc, toUtc } = useMemo(() => windowUtc(0, 8), []);
  const classes = useApi<MyClass[]>("Classes/mine", { id: "mine" });
  const occ = useApi<OccurrenceItem[]>("Occurrences/mine", { id: "home-occ" });
  const progress = useApi<StudentProgress[]>("Progress/mine", { id: "progress-mine" });
  const waitlist = useApi<WaitlistEntryItem[]>("Waitlist/mine", { id: "mine" });
  const inbox = useApi<HomeworkInbox>("Assignments/inbox", { id: "shell-inbox" });
  const news = useApi<ClassAnnouncementItem[]>("Announcements/mine", { id: "ann-mine" });
  const words = useApi<WordBankStats>("WordBank/stats", { id: "shell-words" });
  const invoices = useApi<InvoiceItem[]>("Invoices/mine", { id: "invoices-mine" });
  const { run, busy } = useAction();

  const myClasses = classes.data ?? [];
  const sessionsByClass = useMemo(() => {
    const grouped = new Map<number, OccurrenceItem[]>();
    for (const session of occ.data ?? []) {
      const sessions = grouped.get(session.classId);
      if (sessions) sessions.push(session);
      else grouped.set(session.classId, [session]);
    }
    for (const sessions of grouped.values()) {
      sessions.sort((a, b) => a.sequenceNo - b.sequenceNo);
    }
    return grouped;
  }, [occ.data]);
  const from = Date.parse(fromUtc);
  const to = Date.parse(toUtc);
  const recentOccurrences = (occ.data ?? []).filter((o) => {
    const starts = Date.parse(o.startsAtUtc);
    return starts >= from && starts < to;
  });
  const liveClass = myClasses.find((c) => c.isLive && c.sessionId);
  const upcoming = recentOccurrences
    // A class the teacher already ended keeps its liveSessionId but is no longer live — it is not "upcoming".
    .filter((o) => o.status !== "Cancelled" && new Date(o.endsAtUtc).getTime() > Date.now() && (o.isLive || !o.liveSessionId))
    .sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));
  const next = liveClass ? upcoming.find((o) => o.classId === liveClass.id) ?? null : upcoming[0] ?? null;
  const nextClass = myClasses.find((c) => c.id === (liveClass?.id ?? next?.classId));
  // An occurrence keeps its liveSessionId after the class ends; only `isLive` means the room is open now.
  const nextLiveId = next?.isLive ? next.liveSessionId ?? null : null;
  const sessionId = liveClass?.sessionId ?? nextLiveId;
  const live = Boolean(liveClass || nextLiveId);
  const inPerson = !live && next?.deliveryMode === "InPerson";
  const lobby = useApi<SessionLobby>(live && sessionId ? `LiveSessions/${sessionId}/lobby` : null, { id: `lobby-${sessionId}` });

  const openHw = (inbox.data?.open ?? []).filter((h) => h.submissionStatus == null || h.submissionStatus === "Draft" || h.submissionStatus === 0);
  const offers = (waitlist.data ?? []).filter((w) => w.status === "Offered");
  const unpaid = (invoices.data ?? []).filter((i) => OPEN_INVOICE.has(String(i.status))).sort((a, b) => a.dueDate.localeCompare(b.dueDate))[0];
  const prog = progress.data ?? [];
  const main = prog.find((p) => p.classId === nextClass?.id) ?? prog[0];
  const dueToday = openHw.filter((h) => isToday(h.dueAtUtc)).length;

  // Every class of the day, held ones included; the hero card shows `next`, the rest are listed under it.
  const today = recentOccurrences.filter((o) => o.status !== "Cancelled" && isToday(o.startsAtUtc)).sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));
  const others = today.filter((o) => o.id !== next?.id);
  const todayCount = today.length;
  const line =
    todayCount && dueToday
      ? t("studentHome.todayClassesHw", { count: todayCount, hw: dueToday })
      : todayCount
        ? t("studentHome.todayClasses", { count: todayCount })
        : dueToday
          ? t("studentHome.todayNoClassHw", { hw: dueToday })
          : openHw.length
            ? t("studentHome.openHw", { count: openHw.length })
            : t("studentHome.nothing");

  async function acceptOffer(id: number) {
    const r = await run(`Waitlist/${id}/accept`, "POST", {}, t("studentHome.accepted"));
    if (r.ok) {
      void waitlist.refetch();
      void classes.refetch();
    }
  }
  async function declineOffer(id: number) {
    const r = await run(`Waitlist/${id}/cancel`, "POST", {}, t("studentHome.declined"));
    if (r.ok) void waitlist.refetch();
  }

  if (classes.isLoading) return <LoadingCards n={4} />;

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "360px" }}>
        <div className="flex flex-col gap-4">
          {next || liveClass ? (
            <section className="card navy flex flex-col gap-6" style={{ padding: 26 }}>
              <div className="flex items-center justify-between flex-wrap gap-2">
                <div className="flex items-center gap-2">
                  {live ? (
                    <Pill tone="live" dot>
                      {t("studentHome.started")}
                    </Pill>
                  ) : (
                    <Pill tone="teal">{next ? `${relDay(next.startsAtUtc)} · ${timeLeft(next.startsAtUtc)}` : t("studentHome.nextClass")}</Pill>
                  )}
                  <Lvl level={nextClass?.level} />
                  {inPerson ? <Pill tone="out">{t("modes.InPerson")}</Pill> : null}
                </div>
                {next ? (
                  <span className="sm" style={{ color: "#9DB0C2" }}>
                    {relDay(next.startsAtUtc)} · {fmtTimeRange(next.startsAtUtc, next.endsAtUtc)}
                  </span>
                ) : null}
              </div>
              <div className="flex flex-col gap-1">
                <h2 className="h1">
                  {nextClass?.title ?? next?.classTitle ?? t("studentHome.classFallback")}
                  {next?.sequenceNo ? t("studentHome.session", { count: next.sequenceNo }) : ""}
                </h2>
                <span>
                  {nextClass?.teacherName ?? lobby.data?.teacherName ?? ""}
                  {lobby.data?.agenda.topic ? (
                    <>
                      {" "}
                      · {t("studentHome.todayTopic")} <span className="lat">{lobby.data.agenda.topic}</span>
                    </>
                  ) : null}
                </span>
              </div>
              {lobby.data ? (
                <div className="flex items-center flex-wrap gap-6">
                  {lobby.data.inside.length ? (
                    <span className="flex items-center gap-2">
                      <Avs names={lobby.data.inside.map((p) => p.fullName)} />
                      <span className="sm">{t("studentHome.inside", { count: lobby.data.inside.length })}</span>
                    </span>
                  ) : null}
                  {lobby.data.agenda.steps.length ? (
                    <span className="flex items-center gap-2 sm" style={{ color: "#9DB0C2" }}>
                      <Icon name="clock" size="s" />
                      {lobby.data.agenda.steps.map((s) => s.title).join(" · ")}
                    </span>
                  ) : null}
                </div>
              ) : null}
              <div className="flex items-center flex-wrap gap-2 m-col">
                {live && sessionId ? (
                  <Link className="btn pri lg" href={`/classroom/${sessionId}`}>
                    <Icon name="video" />
                    {t("studentHome.join")}
                  </Link>
                ) : inPerson ? (
                  <span className="btn onnavy lg" aria-disabled="true" style={{ cursor: "default" }}>
                    <Icon name="pin" />
                    {next?.place || t("modes.InPerson")}
                  </span>
                ) : (
                  <span className="btn onnavy lg" aria-disabled="true" style={{ cursor: "default" }}>
                    <Icon name="clock" />
                    {t("studentHome.joinLater")}
                  </span>
                )}
                {nextClass ? (
                  <Link className="btn onnavy lg" href={`/dashboard/classes/${nextClass.id}/learn`}>
                    {t("studentHome.materials")}
                  </Link>
                ) : null}
              </div>
            </section>
          ) : (
            <section className="card flex flex-col gap-4">
              <Empty icon="cal" title={t("studentHome.noClassT")} text={t("studentHome.noClassS")} action={<Link className="btn sec" href="/courses">{t("studentHome.seeCourses")}</Link>} />
            </section>
          )}

          {others.length ? (
            <section className="card flex flex-col gap-4">
              <div className="flex items-center gap-3 justify-between">
                <b className="h3">{next && isToday(next.startsAtUtc) ? t("studentHome.todayMore") : t("studentHome.todayList")}</b>
                <span className="xs mut">{fmtIntl(new Date(), { weekday: "long", day: "numeric", month: "long" })}</span>
              </div>
              <ResponsiveList>{others.map((o) => {
                const over = isOver(o);
                const c = myClasses.find((x) => x.id === o.classId);
                return (
                  <div key={o.id} className="flex items-center gap-4 flex-wrap" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                    <span className="flex flex-col gap-3" style={{ minWidth: 52, gap: 0 }}>
                      <b className="tabular-nums">{fmtTime(o.startsAtUtc)}</b>
                      <span className="xs mut">{o.isLive ? t("studentHome.live") : over ? t("studentHome.held") : t("studentHome.ahead")}</span>
                    </span>
                    <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                      <b className="sm">
                        {c?.title ?? o.classTitle ?? t("studentHome.classFallback")}
                        {o.sequenceNo ? t("studentHome.session", { count: o.sequenceNo }) : ""}
                      </b>
                      <span className="xs mut">
                        {[c?.teacherName, fmtTimeRange(o.startsAtUtc, o.endsAtUtc), o.deliveryMode === "InPerson" ? o.place || t("modes.InPerson") : null].filter(Boolean).join(" · ")}
                      </span>
                    </span>
                    {o.isLive && o.liveSessionId ? (
                      <Link className="btn pri sm" href={`/classroom/${o.liveSessionId}`}>
                        <Icon name="video" size="s" />
                        {t("studentHome.join")}
                      </Link>
                    ) : !over ? (
                      <Link className="btn sec sm" href={`/dashboard/classes/${o.classId}/learn`}>
                        {t("studentHome.materials")}
                      </Link>
                    ) : null}
                  </div>
                );
              })}</ResponsiveList>
            </section>
          ) : null}
        </div>

        <section className="card flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <b className="h3">{t("studentHome.progress")}</b>
            <span className="xs mut">{main?.classTitle ?? ""}</span>
          </div>
          {main ? (
            <>
              <div className="flex items-center gap-6">
                <Donut value={Math.round(main.finalPercent)} label={num(Math.round(main.finalPercent))} large />
                <div className="flex flex-col gap-2 min-w-0 flex-1">
                  {(
                    [
                      [t("studentHome.attendance"), main.attendancePercent, main.weights.attendancePercent],
                      [t("studentHome.homework"), main.homeworkPercent, main.weights.homeworkPercent],
                      [t("studentHome.quizzes"), main.quizPercent, main.weights.quizzesPercent],
                    ] as Array<[string, number | null | undefined, number]>
                  ).map(([label, v, w]) => (
                    <div key={label} className="flex flex-col gap-1">
                      <div className="flex items-center gap-3 justify-between xs">
                        <span className="m6">
                          {label} <span className="faint">{t("studentHome.weight", { value: pct(w) })}</span>
                        </span>
                        <b className="tabular-nums">{v == null ? "—" : pct(Math.round(v))}</b>
                      </div>
                      <Bar value={v ?? 0} tone={v != null && v < 80 ? "warn" : ""} />
                    </div>
                  ))}
                </div>
              </div>
              <p className="xs mut">
                {t("studentHome.summary", {
                  present: main.presentOrExcusedCount,
                  sessions: main.occurrenceCount,
                  hwDone: main.assignmentsCompleted,
                  hw: main.assignmentCount,
                  quizDone: main.quizzesCompleted,
                  quiz: main.quizCount,
                })}
              </p>
            </>
          ) : (
            <p className="sm mut">{t("studentHome.progressEmpty")}</p>
          )}
        </section>
      </div>

      <ResponsiveList>{offers.map((o) => (
        <div key={o.id} className="note navy flex items-center gap-3 flex-wrap">
          <Icon name="flag" />
          <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 200 }}>
            <b className="sm">{t("studentHome.offerT", { name: o.classTitle ?? t("studentHome.classN", { id: o.classId }) })}</b>
            <span className="xs">{o.expiresAt ? t("studentHome.offerUntil", { left: timeLeft(o.expiresAt) }) : t("studentHome.offerSoon")}</span>
          </div>
          <div className="flex items-center gap-2">
            <button type="button" className="btn pri sm" disabled={busy} onClick={() => void acceptOffer(o.id)}>
              {t("studentHome.acceptOffer")}
            </button>
            <button type="button" className="btn ghost sm" disabled={busy} onClick={() => void declineOffer(o.id)}>
              {t("studentHome.declineOffer")}
            </button>
          </div>
        </div>
      ))}</ResponsiveList>

      <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
        <section className="card flex flex-col gap-4">
          <div className="flex items-center gap-3 justify-between">
            <b className="h3">{t("studentHome.homework")}</b>
            <Link className="lnk sm" href="/dashboard/homework">
              {t("studentHome.all")}
            </Link>
          </div>
          {openHw.length ? (
            openHw.slice(0, 3).map((h) => {
              const soon = new Date(h.dueAtUtc).getTime() - Date.now() < 86_400_000;
              return (
                <Link key={h.id} className="flex items-start gap-4" href="/dashboard/homework" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                  <span className={soon ? "ico warn" : "ico"}>
                    <Icon name="inbox" size="s" />
                  </span>
                  <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2, minWidth: 0 }}>
                    <b className="sm">{h.title}</b>
                    <span className="xs mut">
                      {h.classTitle} · {h.submissionStatus === "Draft" || h.submissionStatus === 0 ? t("studentHome.draft") : t("studentHome.notSubmitted")}
                    </span>
                  </span>
                  <Pill tone={soon ? "warn" : "teal"}>{timeLeft(h.dueAtUtc)}</Pill>
                </Link>
              );
            })
          ) : (
            <p className="sm mut">{t("studentHome.noHw")}</p>
          )}
        </section>

        <section className="card flex flex-col gap-4">
          <b className="h3">{t("studentHome.myClasses")}</b>
          {myClasses.length ? (
            myClasses.map((c) => {
              const p = prog.find((x) => x.classId === c.id);
              const nx = upcoming.find((o) => o.classId === c.id);
              const sessions = sessionsByClass.get(c.id) ?? [];
              const done = p && p.occurrenceCount ? Math.round((p.presentOrExcusedCount / Math.max(1, p.occurrenceCount)) * 100) : null;
              return (
                <Link
                  key={c.id}
                  className="flex min-w-0 flex-col gap-2 rounded-xl border border-(--line-2) bg-(--card) p-3 shadow-sm transition-shadow hover:shadow-md"
                  href={`/dashboard/classes/${c.id}/learn`}
                >
                  <span className="flex items-center gap-2">
                    <Lvl level={c.level} />
                    <b className="sm min-w-0 flex-1">{c.title}</b>
                    {c.isLive ? (
                      <Pill tone="live" dot>
                        {t("studentHome.live")}
                      </Pill>
                    ) : nx ? (
                      <span className="xs mut">
                        {relDay(nx.startsAtUtc)} {fmtTime(nx.startsAtUtc)}
                      </span>
                    ) : null}
                  </span>
                  <span className="xs mut">{[c.teacherName, c.termName].filter(Boolean).join(" · ")}</span>
                  {sessions.length > 0 ? (
                    <div className="flex flex-col gap-2 border-t border-(--line) pt-3">
                      <span className="text-xs font-semibold text-(--text)">
                        {t("studentHome.sessionCount", { count: sessions.length })}
                      </span>
                      <ol role="list" className="m-0 flex list-none flex-wrap gap-1.5 p-0">
                        <ResponsiveList inList>{sessions.map((session) => {
                          const tone = sessionTone(session);
                          const number = num(session.sequenceNo);
                          const status = session.isLive && tone === "pending" ? "live" : tone;
                          const label = t("studentHome.sessionLabel", {
                            number,
                            status: t(`studentHome.sessionStatus.${status}`),
                          });
                          return (
                            <li
                              key={session.id}
                              title={label}
                              className={`grid size-8 shrink-0 place-items-center rounded-full border text-xs font-semibold tabular-nums ${SESSION_TONES[tone]}`}
                            >
                              <span aria-hidden="true">{number}</span>
                              <span className="sr-only">{label}</span>
                            </li>
                          );
                        })}</ResponsiveList>
                      </ol>
                    </div>
                  ) : null}
                  {p ? (
                    <span className="flex items-center gap-2 xs">
                      <Bar value={p.finalPercent} />
                      <span className="tabular-nums mut whitespace-nowrap">
                        {t("studentHome.grade", { value: pct(Math.round(p.finalPercent)) })}
                        {done != null ? t("studentHome.attendanceShort", { value: pct(done) }) : ""}
                      </span>
                    </span>
                  ) : null}
                </Link>
              );
            })
          ) : (
            <p className="sm mut">{t("studentHome.noClasses")}</p>
          )}
        </section>

        <section className="card flex flex-col gap-4">
          <b className="h3">{t("studentHome.news")}</b>
          {(news.data ?? []).length ? (
            (news.data ?? []).slice(0, 4).map((a) => (
              <div key={`${a.classId}-${a.id}`} className="flex items-start gap-2">
                <Av name={a.authorName} size="s" />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
                  <span className="xs">
                    <b>{a.authorName}</b> · <span className="faint">{ago(a.publishedAt)}</span>
                  </span>
                  <b className="sm">{a.title}</b>
                  {a.classTitle ? <span className="xs mut">{a.classTitle}</span> : null}
                  <span className="sm">{a.body}</span>
                </span>
              </div>
            ))
          ) : (
            <p className="sm mut">{t("studentHome.noNews")}</p>
          )}
        </section>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2">
        <section className="card flex items-center gap-4 flex-wrap">
          <span className="ico l navy">
            <Icon name="words" size="l" />
          </span>
          <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
            <b className="h3">{t("studentHome.myWords")}</b>
            <span className="sm mut">
              {t("studentHome.wordsLine", { total: words.data?.total ?? 0, due: words.data?.dueCount ?? 0 })}
            </span>
          </div>
          <Link className="btn sec" href="/dashboard/words">
            {words.data?.dueCount ? t("studentHome.review5") : t("studentHome.seeWords")}
          </Link>
        </section>
        {unpaid ? (
          <section className="card flex items-center gap-4 flex-wrap">
            <span className="ico l warn">
              <Icon name="receipt" size="l" />
            </span>
            <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
              <b className="h3">{t("studentHome.invoiceOf", { name: unpaid.classTitle ?? t("studentHome.invoiceNo", { id: unpaid.id }) })}</b>
              <span className="sm mut tabular-nums">
                <Money amount={unpaid.remainingAmount ?? unpaid.netAmount} currency={unpaid.currency} /> · {t("studentHome.due", { date: fmtDayDate(unpaid.dueDate) })}
              </span>
            </div>
            <Link className="btn pri" href="/dashboard/invoices">
              {t("studentHome.pay")}
            </Link>
          </section>
        ) : (
          <section className="card flex items-center gap-4 flex-wrap">
            <span className="ico l ok">
              <Icon name="receipt" size="l" />
            </span>
            <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2 }}>
              <b className="h3">{t("studentHome.invoices")}</b>
              <span className="sm mut">{t("studentHome.noUnpaid")}</span>
            </div>
            <Link className="btn sec" href="/dashboard/invoices">
              {t("studentHome.seeInvoices")}
            </Link>
          </section>
        )}
      </div>
    </>
  );
}
