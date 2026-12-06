"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import PublicShell from "@components/shell/PublicShell";
import { Chips, ErrorNote, Icon, Kpi, LoadingCards, Pill } from "@components/ui/kit";
import { dayDateFa, fa, leftFa, timeFa, timeRangeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import type { SessionSummary } from "@models/redesign";

const TAGS = [
  { value: "av-good", label: "صدا و تصویر خوب بود" },
  { value: "groups-useful", label: "گروه‌ها مفید بود" },
  { value: "clear", label: "توضیح‌ها روشن بود" },
  { value: "too-fast", label: "سرعت زیاد بود" },
  { value: "connection", label: "مشکل اتصال داشتم" },
];

const ATTENDANCE_FA: Record<string, string> = { Present: "حاضر", Late: "با تأخیر", Absent: "غایب", Excused: "غیبت موجه" };

export default function SummaryClient({ sessionId }: { sessionId: string }) {
  const { data, error, isLoading, refetch } = useApi<SessionSummary>(/^\d+$/.test(sessionId) ? `LiveSessions/${sessionId}/summary` : null, { id: `summary-${sessionId}` });
  const { run, busy } = useAction();
  const [rating, setRating] = useState(0);
  const [tags, setTags] = useState<string[]>([]);
  const [comment, setComment] = useState("");
  const [sent, setSent] = useState(false);
  const [allSaved, setAllSaved] = useState(false);

  useEffect(() => {
    if (data?.myFeedback) {
      setRating(data.myFeedback.rating);
      setTags(data.myFeedback.tags ?? []);
      setComment(data.myFeedback.comment ?? "");
      setSent(true);
    }
  }, [data?.myFeedback]);

  async function submit() {
    if (!rating) return;
    const r = await run(`LiveSessions/${sessionId}/feedback`, "POST", { rating, tags, comment: comment.trim() || null }, "ممنون؛ نظر شما ثبت شد");
    if (r.ok) setSent(true);
  }

  async function saveAll() {
    const r = await run(`LiveSessions/${sessionId}/vocabulary/save`, "POST", {}, "همهٔ واژه‌ها در واژه‌های من ذخیره شد");
    if (r.ok) {
      setAllSaved(true);
      void refetch();
    }
  }

  const s = data;
  const live = s && s.status !== "Closed";
  const unsaved = s ? s.words.filter((w) => !w.savedByMe).length : 0;
  const talkDelta =
    s && s.previousTalkMinutes != null
      ? s.talkMinutes > s.previousTalkMinutes
        ? "بیشتر از جلسهٔ قبل"
        : s.talkMinutes < s.previousTalkMinutes
          ? "کمتر از جلسهٔ قبل"
          : "مثل جلسهٔ قبل"
      : undefined;

  return (
    <PublicShell noFooter>
      <section className="py-8 sm:py-12">
        <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10" style={{ maxWidth: 880 }}>
          {isLoading ? (
            <LoadingCards n={3} />
          ) : error || !s ? (
            <ErrorNote text={error ?? "خلاصهٔ جلسه دریافت نشد."} onRetry={() => void refetch()} />
          ) : (
            <div className="flex flex-col gap-6">
              <div className="flex flex-col gap-2" style={{ alignItems: "center", textAlign: "center" }}>
                <span className={live ? "ico l" : "ico l ok"} style={{ width: 64, height: 64, borderRadius: "50%" }}>
                  <Icon name={live ? "video" : "check"} size="l" />
                </span>
                <h1 className="h1">
                  {s.sequenceNo ? `جلسهٔ ${fa(s.sequenceNo)}` : "جلسه"} {live ? "هنوز در جریان است" : "تمام شد"}
                </h1>
                <p className="mut">
                  {s.classTitle} · {s.teacherName} · {s.endedAt ? timeRangeFa(s.startedAt, s.endedAt) : `شروع ${timeFa(s.startedAt)}`}
                </p>
                {s.topic ? (
                  <p className="sm">
                    موضوع: <b className="lat">{s.topic}</b>
                  </p>
                ) : null}
                {live ? (
                  <Link className="btn pri" href={`/classroom/${sessionId}`}>
                    <Icon name="video" size="s" />
                    بازگشت به کلاس
                  </Link>
                ) : null}
              </div>

              <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-3">
                <Kpi
                  label="مدت حضور شما"
                  value={
                    <>
                      {fa(s.presentMinutes)} <small>دقیقه</small>
                    </>
                  }
                  delta={s.suggestedAttendance ? `ثبت پیشنهادی: ${ATTENDANCE_FA[s.suggestedAttendance] ?? s.suggestedAttendance}` : s.sessionMinutes ? `از ${fa(s.sessionMinutes)} دقیقه` : undefined}
                  icon="clock"
                  tone="ok"
                />
                <Kpi
                  label="صحبت شما"
                  value={
                    <>
                      {fa(s.talkMinutes)} <small>دقیقه</small>
                    </>
                  }
                  delta={talkDelta}
                  deltaTone={s.previousTalkMinutes != null && s.talkMinutes > s.previousTalkMinutes ? "up" : undefined}
                  icon="chat"
                />
                <Kpi label="واژه‌های ذخیره‌شده" value={fa(allSaved ? s.words.length : s.wordsSaved)} delta="در «واژه‌های من»" icon="words" tone="navy" href="/dashboard/words" />
              </div>

              <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[minmax(0,1fr)_var(--aside,360px)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "340px" }}>
                <div className="card flex flex-col gap-4">
                  <div className="flex items-center gap-3 justify-between">
                    <b className="h3">واژه‌های امروز</b>
                    <Link className="lnk sm" href="/dashboard/words">
                      مرور با فلش‌کارت
                    </Link>
                  </div>
                  {s.words.length ? (
                    <div className="flex items-center flex-wrap gap-2">
                      {s.words.map((w) => (
                        <Pill key={w.id} tone={w.savedByMe || allSaved ? "navy" : "out"} className="lat ltr" style={{ height: 32, fontSize: 14, paddingInline: 12 }} title={w.meaning ?? undefined}>
                          {w.word}
                        </Pill>
                      ))}
                    </div>
                  ) : (
                    <p className="sm mut">در این جلسه واژه‌ای سنجاق نشد.</p>
                  )}
                  {unsaved > 0 && !allSaved ? (
                    <button type="button" className="btn soft sm" style={{ alignSelf: "flex-start" }} onClick={() => void saveAll()} disabled={busy}>
                      <Icon name="plus" size="s" />
                      ذخیرهٔ {fa(unsaved)} واژهٔ دیگر
                    </button>
                  ) : null}
                </div>
                <div className="card flex flex-col gap-2">
                  <b className="h4">تکلیف این جلسه</b>
                  {s.homework.length ? (
                    s.homework.map((h) => (
                      <Link key={h.id} className="flex items-center gap-2" href="/dashboard/homework">
                        <Icon name="inbox" size="s" />
                        <span className="min-w-0 flex-1 sm m6">{h.title}</span>
                        <Pill tone="warn">مهلت {leftFa(h.dueAtUtc)}</Pill>
                      </Link>
                    ))
                  ) : (
                    <span className="sm mut">تکلیفی برای این جلسه ثبت نشده است.</span>
                  )}
                  <div className="m-0 h-px border-0 bg-(--line-2)" />
                  <b className="h4">جلسهٔ بعد</b>
                  <span className="sm flex items-center gap-2">
                    <Icon name="cal" size="s" />
                    {s.nextSessionStartsAtUtc ? `${dayDateFa(s.nextSessionStartsAtUtc)} · ${timeFa(s.nextSessionStartsAtUtc)}` : "هنوز زمان‌بندی نشده است"}
                  </span>
                </div>
              </div>

              <div className="card flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center" }}>
                <b className="h3">{sent ? "ممنون از نظرتان" : "جلسهٔ امروز چطور بود؟"}</b>
                <div className="flex items-center gap-1" role="radiogroup" aria-label="امتیاز جلسه">
                  {[1, 2, 3, 4, 5].map((i) => (
                    <button
                      key={i}
                      type="button"
                      role="radio"
                      aria-checked={rating === i}
                      className="btn ghost ic"
                      aria-label={`${fa(i)} ستاره`}
                      style={{ color: i <= rating ? "#E2A429" : "var(--line)" }}
                      onClick={() => {
                        setRating(i);
                        setSent(false);
                      }}
                    >
                      <svg viewBox="0 0 24 24" width="30" height="30" fill="currentColor" aria-hidden="true">
                        <path d="m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z" />
                      </svg>
                    </button>
                  ))}
                </div>
                {rating ? (
                  <>
                    <Chips
                      items={TAGS}
                      value={tags}
                      onChange={(v) => {
                        setTags((t) => (t.includes(v) ? t.filter((x) => x !== v) : [...t, v]));
                        setSent(false);
                      }}
                      label="برچسب‌های سریع"
                    />
                    <label className="fld" style={{ width: "100%", maxWidth: 520 }}>
                      <span className="sr-only">توضیح بیشتر</span>
                      <textarea
                        className="inp"
                        rows={2}
                        value={comment}
                        maxLength={500}
                        onChange={(e) => {
                          setComment(e.target.value);
                          setSent(false);
                        }}
                        placeholder="اگر نکته‌ای دارید بنویسید (اختیاری)"
                      />
                    </label>
                    {!sent ? (
                      <button type="button" className="btn pri" onClick={() => void submit()} disabled={busy}>
                        ثبت نظر
                      </button>
                    ) : (
                      <span className="sm mut flex items-center gap-1">
                        <Icon name="check" size="s" />
                        نظر شما ثبت شد و فقط برای مدیریت آموزشی نمایش داده می‌شود.
                      </span>
                    )}
                  </>
                ) : (
                  <span className="sm mut">برای انتخاب بزنید</span>
                )}
              </div>

              <div className="flex items-center flex-wrap gap-2" style={{ justifyContent: "center" }}>
                <Link className="btn pri" href="/dashboard">
                  بازگشت به داشبورد
                </Link>
                {s.homework.length ? (
                  <Link className="btn sec" href="/dashboard/homework">
                    دیدن تکلیف
                  </Link>
                ) : null}
              </div>
            </div>
          )}
        </div>
      </section>
    </PublicShell>
  );
}
