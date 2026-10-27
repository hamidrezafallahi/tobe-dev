"use client";

import Link from "next/link";
import { useMemo } from "react";

import { Greet, windowUtc, type MyClass } from "@components/dash/common";
import { Av, Avs, Bar, Donut, Empty, Icon, LoadingCards, Lvl, Money, Pill } from "@components/ui/kit";
import { agoFa, dayDateFa, fa, leftFa, pct, relDayFa, timeFa, timeRangeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { ClassAnnouncementItem, HomeworkInbox, InvoiceItem, OccurrenceItem, StudentProgress, WaitlistEntryItem } from "@models/index";
import type { SessionLobby, WordBankStats } from "@models/redesign";
import { useAppSelector } from "@store/index";

const OPEN_INVOICE = new Set(["Issued", "PartiallyPaid", "Overdue"]);

export default function StudentHome() {
  const user = useAppSelector((s) => s.auth.user);
  const { fromUtc, toUtc } = useMemo(() => windowUtc(0, 8), []);
  const classes = useApi<MyClass[]>("Classes/mine", { id: "mine" });
  const occ = useApi<OccurrenceItem[]>(`Occurrences/mine?fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`, { id: "home-occ" });
  const progress = useApi<StudentProgress[]>("Progress/mine", { id: "progress-mine" });
  const waitlist = useApi<WaitlistEntryItem[]>("Waitlist/mine", { id: "mine" });
  const inbox = useApi<HomeworkInbox>("Assignments/inbox", { id: "shell-inbox" });
  const news = useApi<ClassAnnouncementItem[]>("Announcements/mine", { id: "ann-mine" });
  const words = useApi<WordBankStats>("WordBank/stats", { id: "shell-words" });
  const invoices = useApi<InvoiceItem[]>("Invoices/mine", { id: "invoices-mine" });
  const { run, busy } = useAction();

  const myClasses = classes.data ?? [];
  const liveClass = myClasses.find((c) => c.isLive && c.sessionId);
  const upcoming = (occ.data ?? [])
    // A class the teacher already ended keeps its liveSessionId but is no longer live — it is not "upcoming".
    .filter((o) => o.status !== "Cancelled" && new Date(o.endsAtUtc).getTime() > Date.now() && (o.isLive || !o.liveSessionId))
    .sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc));
  const next = liveClass ? upcoming.find((o) => o.classId === liveClass.id) ?? null : upcoming[0] ?? null;
  const nextClass = myClasses.find((c) => c.id === (liveClass?.id ?? next?.classId));
  // An occurrence keeps its liveSessionId after the class ends; only `isLive` means the room is open now.
  const nextLiveId = next?.isLive ? next.liveSessionId ?? null : null;
  const sessionId = liveClass?.sessionId ?? nextLiveId;
  const live = Boolean(liveClass || nextLiveId);
  const lobby = useApi<SessionLobby>(live && sessionId ? `LiveSessions/${sessionId}/lobby` : null, { id: `lobby-${sessionId}` });

  const openHw = (inbox.data?.open ?? []).filter((h) => h.submissionStatus == null || h.submissionStatus === "Draft" || h.submissionStatus === 0);
  const offers = (waitlist.data ?? []).filter((w) => w.status === "Offered");
  const unpaid = (invoices.data ?? []).filter((i) => OPEN_INVOICE.has(String(i.status))).sort((a, b) => a.dueDate.localeCompare(b.dueDate))[0];
  const prog = progress.data ?? [];
  const main = prog.find((p) => p.classId === nextClass?.id) ?? prog[0];
  const dueToday = openHw.filter((h) => new Date(h.dueAtUtc).toDateString() === new Date().toDateString()).length;

  const todayCount = upcoming.filter((o) => new Date(o.startsAtUtc).toDateString() === new Date().toDateString()).length;
  const line =
    todayCount || dueToday
      ? `امروز ${todayCount ? `${fa(todayCount)} کلاس` : "کلاسی ندارید"}${dueToday ? ` و ${fa(dueToday)} تکلیف با مهلت امروز` : ""} دارید.`
      : openHw.length
        ? `${fa(openHw.length)} تکلیف باز دارید.`
        : "برای امروز کار خاصی نمانده است.";

  async function acceptOffer(id: number) {
    const r = await run(`Waitlist/${id}/accept`, "POST", {}, "ثبت‌نام از صف پذیرفته شد");
    if (r.ok) {
      void waitlist.refetch();
      void classes.refetch();
    }
  }
  async function declineOffer(id: number) {
    const r = await run(`Waitlist/${id}/cancel`, "POST", {}, "پیشنهاد رد شد");
    if (r.ok) void waitlist.refetch();
  }

  if (classes.isLoading) return <LoadingCards n={4} />;

  return (
    <>
      <Greet name={user?.fullName} line={line} />

      <div className="split t-stack" style={{ ["--aside" as string]: "360px" }}>
        {next || liveClass ? (
          <section className="card navy col gap-l" style={{ padding: 26 }}>
            <div className="row between wrap-r gap-s">
              <div className="row gap-s">
                {live ? (
                  <Pill tone="live" dot>
                    کلاس شروع شده
                  </Pill>
                ) : (
                  <Pill tone="teal">{next ? `${relDayFa(next.startsAtUtc)} · ${leftFa(next.startsAtUtc)}` : "کلاس بعدی"}</Pill>
                )}
                <Lvl level={nextClass?.level} />
              </div>
              {next ? (
                <span className="sm" style={{ color: "#9DB0C2" }}>
                  {relDayFa(next.startsAtUtc)} · {timeRangeFa(next.startsAtUtc, next.endsAtUtc)}
                </span>
              ) : null}
            </div>
            <div className="col gap-xs">
              <h2 className="h1">
                {nextClass?.title ?? next?.classTitle ?? "کلاس"}
                {next?.sequenceNo ? ` · جلسهٔ ${fa(next.sequenceNo)}` : ""}
              </h2>
              <span>
                {nextClass?.teacherName ?? lobby.data?.teacherName ?? ""}
                {lobby.data?.agenda.topic ? (
                  <>
                    {" "}
                    · موضوع امروز: <span className="lat">{lobby.data.agenda.topic}</span>
                  </>
                ) : null}
              </span>
            </div>
            {lobby.data ? (
              <div className="row wrap-r gap-l">
                {lobby.data.inside.length ? (
                  <span className="row gap-s">
                    <Avs names={lobby.data.inside.map((p) => p.fullName)} />
                    <span className="sm">{fa(lobby.data.inside.length)} نفر داخل کلاس‌اند</span>
                  </span>
                ) : null}
                {lobby.data.agenda.steps.length ? (
                  <span className="row gap-s sm" style={{ color: "#9DB0C2" }}>
                    <Icon name="clock" size="s" />
                    {lobby.data.agenda.steps.map((s) => s.title).join(" · ")}
                  </span>
                ) : null}
              </div>
            ) : null}
            <div className="row wrap-r gap-s m-col">
              {live && sessionId ? (
                <Link className="btn pri lg" href={`/classroom/${sessionId}`}>
                  <Icon name="video" />
                  ورود به کلاس
                </Link>
              ) : (
                <span className="btn onnavy lg" aria-disabled="true" style={{ cursor: "default" }}>
                  <Icon name="clock" />
                  ورود از زمان شروع کلاس فعال می‌شود
                </span>
              )}
              {nextClass ? (
                <Link className="btn onnavy lg" href={`/dashboard/classes/${nextClass.id}/learn`}>
                  مواد جلسه
                </Link>
              ) : null}
            </div>
          </section>
        ) : (
          <section className="card col gap-m">
            <Empty icon="cal" title="کلاسی در هفتهٔ پیش رو ندارید" text="اگر تازه ثبت‌نام کرده‌اید، برنامهٔ کلاس به‌زودی در تقویم شما می‌آید." action={<Link className="btn sec" href="/courses">دیدن دوره‌ها</Link>} />
          </section>
        )}

        <section className="card col gap-m">
          <div className="row between">
            <b className="h3">پیشرفت من</b>
            <span className="xs mut">{main?.classTitle ?? ""}</span>
          </div>
          {main ? (
            <>
              <div className="row gap-l">
                <Donut value={Math.round(main.finalPercent)} label={fa(Math.round(main.finalPercent))} large />
                <div className="col gap-s grow">
                  {(
                    [
                      ["حضور", main.attendancePercent, main.weights.attendancePercent],
                      ["تکالیف", main.homeworkPercent, main.weights.homeworkPercent],
                      ["آزمون‌ها", main.quizPercent, main.weights.quizzesPercent],
                    ] as Array<[string, number | null | undefined, number]>
                  ).map(([t, v, w]) => (
                    <div key={t} className="col gap-xs">
                      <div className="row between xs">
                        <span className="m6">
                          {t} <span className="faint">· وزن {pct(w)}</span>
                        </span>
                        <b className="num">{v == null ? "—" : pct(Math.round(v))}</b>
                      </div>
                      <Bar value={v ?? 0} tone={v != null && v < 80 ? "warn" : ""} />
                    </div>
                  ))}
                </div>
              </div>
              <p className="xs mut">
                {fa(main.presentOrExcusedCount)} از {fa(main.occurrenceCount)} جلسه حاضر · {fa(main.assignmentsCompleted)} از {fa(main.assignmentCount)} تکلیف · {fa(main.quizzesCompleted)} از {fa(main.quizCount)} آزمون
              </p>
            </>
          ) : (
            <p className="sm mut">بعد از اولین جلسه و تکلیف، پیشرفت شما اینجا نمایش داده می‌شود.</p>
          )}
        </section>
      </div>

      {offers.map((o) => (
        <div key={o.id} className="note navy row wrap-r">
          <Icon name="flag" />
          <div className="col grow" style={{ gap: 0, minWidth: 200 }}>
            <b className="sm">یک جای خالی در «{o.classTitle ?? `کلاس ${fa(o.classId)}`}» برای شما نگه داشته‌ایم</b>
            <span className="xs">{o.expiresAt ? `تا ${leftFa(o.expiresAt)} فرصت دارید پاسخ دهید.` : "هر چه زودتر پاسخ دهید."}</span>
          </div>
          <div className="row gap-s">
            <button type="button" className="btn pri sm" disabled={busy} onClick={() => void acceptOffer(o.id)}>
              پذیرش ثبت‌نام
            </button>
            <button type="button" className="btn ghost sm" disabled={busy} onClick={() => void declineOffer(o.id)}>
              نه، ممنون
            </button>
          </div>
        </div>
      ))}

      <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
        <section className="card col gap-m">
          <div className="row between">
            <b className="h3">تکالیف</b>
            <Link className="lnk sm" href="/dashboard/homework">
              همه
            </Link>
          </div>
          {openHw.length ? (
            openHw.slice(0, 3).map((h) => {
              const soon = new Date(h.dueAtUtc).getTime() - Date.now() < 86_400_000;
              return (
                <Link key={h.id} className="row top gap-m" href="/dashboard/homework" style={{ padding: 12, borderRadius: 12, background: "var(--paper)" }}>
                  <span className={soon ? "ico warn" : "ico"}>
                    <Icon name="inbox" size="s" />
                  </span>
                  <span className="col grow" style={{ gap: 2, minWidth: 0 }}>
                    <b className="sm">{h.title}</b>
                    <span className="xs mut">
                      {h.classTitle} · {h.submissionStatus === "Draft" || h.submissionStatus === 0 ? "پیش‌نویس" : "تحویل نشده"}
                    </span>
                  </span>
                  <Pill tone={soon ? "warn" : "teal"}>{leftFa(h.dueAtUtc)}</Pill>
                </Link>
              );
            })
          ) : (
            <p className="sm mut">تکلیف باز ندارید.</p>
          )}
        </section>

        <section className="card col gap-m">
          <b className="h3">کلاس‌های من</b>
          {myClasses.length ? (
            myClasses.map((c) => {
              const p = prog.find((x) => x.classId === c.id);
              const nx = upcoming.find((o) => o.classId === c.id);
              const done = p && p.occurrenceCount ? Math.round((p.presentOrExcusedCount / Math.max(1, p.occurrenceCount)) * 100) : null;
              return (
                <Link key={c.id} className="col gap-s" href={`/dashboard/classes/${c.id}/learn`} style={{ padding: 12, borderRadius: 12, border: "1px solid var(--line-2)" }}>
                  <span className="row gap-s">
                    <Lvl level={c.level} />
                    <b className="sm grow">{c.title}</b>
                    {c.isLive ? (
                      <Pill tone="live" dot>
                        زنده
                      </Pill>
                    ) : nx ? (
                      <span className="xs mut">
                        {relDayFa(nx.startsAtUtc)} {timeFa(nx.startsAtUtc)}
                      </span>
                    ) : null}
                  </span>
                  <span className="xs mut">{[c.teacherName, c.termName].filter(Boolean).join(" · ")}</span>
                  {p ? (
                    <span className="row gap-s xs">
                      <Bar value={p.finalPercent} />
                      <span className="num mut" style={{ whiteSpace: "nowrap" }}>
                        نمره {pct(Math.round(p.finalPercent))}
                        {done != null ? ` · حضور ${pct(done)}` : ""}
                      </span>
                    </span>
                  ) : null}
                </Link>
              );
            })
          ) : (
            <p className="sm mut">هنوز در کلاسی ثبت‌نام نشده‌اید.</p>
          )}
        </section>

        <section className="card col gap-m">
          <b className="h3">اعلان‌های کلاس</b>
          {(news.data ?? []).length ? (
            (news.data ?? []).slice(0, 4).map((a) => (
              <div key={a.id} className="row top gap-s">
                <Av name={a.authorName} size="s" />
                <span className="col grow" style={{ gap: 2 }}>
                  <span className="xs">
                    <b>{a.authorName}</b> · <span className="faint">{agoFa(a.publishedAt)}</span>
                  </span>
                  <span className="sm">{a.body}</span>
                </span>
              </div>
            ))
          ) : (
            <p className="sm mut">اعلان تازه‌ای نیست.</p>
          )}
        </section>
      </div>

      <div className="g" style={{ ["--c" as string]: 2, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
        <section className="card row gap-m wrap-r">
          <span className="ico l navy">
            <Icon name="words" size="l" />
          </span>
          <div className="col grow" style={{ gap: 2 }}>
            <b className="h3">واژه‌های من</b>
            <span className="sm mut">
              {fa(words.data?.total ?? 0)} واژه · {fa(words.data?.dueCount ?? 0)} کارت برای مرور امروز
            </span>
          </div>
          <Link className="btn sec" href="/dashboard/words">
            {words.data?.dueCount ? "مرور ۵ دقیقه‌ای" : "دیدن واژه‌ها"}
          </Link>
        </section>
        {unpaid ? (
          <section className="card row gap-m wrap-r">
            <span className="ico l warn">
              <Icon name="receipt" size="l" />
            </span>
            <div className="col grow" style={{ gap: 2 }}>
              <b className="h3">فاکتور {unpaid.classTitle ?? `شمارهٔ ${fa(unpaid.id)}`}</b>
              <span className="sm mut num">
                <Money amount={unpaid.remainingAmount ?? unpaid.netAmount} currency={unpaid.currency} /> · سررسید {dayDateFa(unpaid.dueDate)}
              </span>
            </div>
            <Link className="btn pri" href="/dashboard/invoices">
              پرداخت
            </Link>
          </section>
        ) : (
          <section className="card row gap-m wrap-r">
            <span className="ico l ok">
              <Icon name="receipt" size="l" />
            </span>
            <div className="col grow" style={{ gap: 2 }}>
              <b className="h3">فاکتورها</b>
              <span className="sm mut">فاکتور پرداخت‌نشده‌ای ندارید.</span>
            </div>
            <Link className="btn sec" href="/dashboard/invoices">
              دیدن فاکتورها
            </Link>
          </section>
        )}
      </div>
    </>
  );
}
