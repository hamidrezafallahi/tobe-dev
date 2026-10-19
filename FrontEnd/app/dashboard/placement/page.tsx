"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { CANDO, canDo } from "@components/site/blocks";
import { Bar, Empty, Icon, LoadingCards, Lvl, PageHead, cx } from "@components/ui/kit";
import { dayDateFa, fa } from "@lib/fa";
import { hasStaffAccess } from "@lib/utils";
import { useAction, useApi } from "@lib/useApi";
import type { PlacementAttemptItem, PlacementTestDetail, PlacementTestSummary } from "@models/index";
import { useAppSelector } from "@store/index";

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const KEY = "tobe.placement.answers";

function Result({ attempt, again }: { attempt: PlacementAttemptItem; again?: () => void }) {
  const level = attempt.recommendedLevel ?? "";
  const base = level.replace("+", "").replace("Pre-", "");
  const idx = CANDO.findIndex(([l]) => l === base);
  const name = idx >= 0 ? CANDO[idx][1] : "";
  return (
    <div className="card col gap-l" style={{ maxWidth: 760, marginInline: "auto", width: "100%" }}>
      <div className="col gap-s" style={{ alignItems: "center", textAlign: "center" }}>
        <span className="xs mut">سطح پیشنهادی شما</span>
        <Lvl level={level} large />
        <h1 className="h1">
          {name ? `${name} · ` : ""}
          <span className="lat">{level || "—"}</span>
        </h1>
        {canDo(level) ? <p className="lead" style={{ textAlign: "center" }}>{canDo(level)}</p> : null}
        {attempt.rawScore != null && attempt.totalQuestions ? (
          <span className="sm mut">
            {fa(attempt.rawScore)} پاسخ درست از {fa(attempt.totalQuestions)} · {attempt.completedAt ? dayDateFa(attempt.completedAt) : ""}
          </span>
        ) : null}
      </div>
      <div className="ladder" style={{ gridTemplateColumns: "repeat(6,minmax(0,1fr))", gap: 6 }} aria-hidden="true">
        {CANDO.map(([l], i) => (
          <div key={l} className="col gap-xs" style={{ alignItems: "center" }}>
            <span style={{ height: 16 + i * 10, width: "100%", borderRadius: 6, background: i === idx ? "var(--teal)" : i < idx ? "var(--teal-1)" : "var(--line-2)" }} />
            <span className={cx("lat xs", i === idx ? "b" : "mut")}>{l}</span>
          </div>
        ))}
      </div>
      <div className="note navy">
        <Icon name="info" />
        <span className="sm">پذیرش نتیجه را می‌بیند و کلاس هم‌سطح با جای خالی را به شما پیشنهاد می‌دهد. نتیجهٔ این آزمون دیگر قابل تغییر نیست.</span>
      </div>
      <div className="row wrap-r gap-s" style={{ justifyContent: "center" }}>
        <Link className="btn pri" href={base ? `/courses?level=${encodeURIComponent(base)}` : "/courses"}>
          دوره‌های {base || "مناسب"}
        </Link>
        <Link className="btn sec" href="/dashboard">
          بازگشت به خانه
        </Link>
        {again ? (
          <button type="button" className="btn ghost" onClick={again}>
            دیدن آزمون
          </button>
        ) : null}
      </div>
    </div>
  );
}

/** Online placement test: one question per screen, question map, then a CEFR recommendation. */
export default function DashboardPlacementPage() {
  const role = useAppSelector((s) => s.auth.role);
  const isStaff = hasStaffAccess(role);
  const list = useApi<PlacementTestSummary[]>("Placement", { id: "placement-list" });
  const testId = (list.data ?? []).find((t) => t.isPublished)?.id ?? list.data?.[0]?.id;
  const detail = useApi<PlacementTestDetail>(testId ? `Placement/${testId}` : null, { id: `placement-${testId}` });
  const mine = useApi<PlacementAttemptItem[]>("Placement/attempts/mine", { id: "placement-mine" });
  const { run, busy } = useAction();
  const [answers, setAnswers] = useState<Record<number, number>>({});
  const [i, setI] = useState(0);
  const [preview, setPreview] = useState(false);

  const questions = useMemo(() => detail.data?.questions ?? [], [detail.data]);
  const latest = (mine.data ?? []).find((a) => a.completedAt && a.recommendedLevel) ?? null;

  // Keep answers across reloads until the test is sent.
  useEffect(() => {
    try {
      const raw = window.sessionStorage.getItem(`${KEY}.${testId}`);
      if (raw) setAnswers(JSON.parse(raw) as Record<number, number>);
    } catch {
      /* ignore */
    }
  }, [testId]);
  useEffect(() => {
    try {
      if (testId) window.sessionStorage.setItem(`${KEY}.${testId}`, JSON.stringify(answers));
    } catch {
      /* ignore */
    }
  }, [answers, testId]);

  async function submit() {
    if (!testId) return;
    const missing = questions.findIndex((q) => !answers[q.id]);
    if (missing >= 0) {
      setI(missing);
      return;
    }
    const r = await run<PlacementAttemptItem>(`Placement/${testId}/attempts`, "POST", { answers: questions.map((q) => ({ questionId: q.id, choiceId: answers[q.id] })) }, "آزمون ثبت شد");
    if (r.ok) {
      try {
        window.sessionStorage.removeItem(`${KEY}.${testId}`);
      } catch {
        /* ignore */
      }
      setPreview(false);
      void mine.refetch();
    }
  }

  const q = questions[i];
  const answered = questions.filter((x) => answers[x.id]).length;

  return (
    <DashShell title="آزمون تعیین سطح" back="/dashboard">
      {isStaff ? (
        <div className="note navy row wrap-r">
          <Icon name="info" />
          <span className="sm grow">این همان آزمونی است که زبان‌آموزان می‌بینند. نتیجه‌ها را از مسیر پذیرش بررسی کنید.</span>
          <Link className="btn sec sm" href="/dashboard/placement/admit">
            پذیرش از تعیین سطح
          </Link>
        </div>
      ) : null}
      {list.isLoading || mine.isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : latest && !preview && !isStaff ? (
        <Result attempt={latest} />
      ) : !testId || !detail.data ? (
        detail.isLoading ? (
          <LoadingCards n={1} h={260} />
        ) : (
          <Empty icon="target" title="آزمون منتشرشده‌ای نیست" text="برای تعیین سطح حضوری یا تلفنی، درخواست بدهید." action={<Link className="btn pri" href="/placement-request">درخواست تعیین سطح</Link>} />
        )
      ) : questions.length === 0 ? (
        <Empty icon="target" title="این آزمون هنوز سؤالی ندارد" />
      ) : (
        <div className="col gap-l" style={{ maxWidth: 820, marginInline: "auto", width: "100%" }}>
          <PageHead title={detail.data.title} sub="به هر سؤال یک پاسخ بدهید. می‌توانید با نقشهٔ سؤال‌ها برگردید و پاسخ را عوض کنید." />
          <div className="col gap-s">
            <div className="row between">
              <b className="h3">آزمون تعیین سطح</b>
              <span className="sm mut num">
                سؤال {fa(i + 1)} از {fa(questions.length)}
              </span>
            </div>
            <Bar value={((i + 1) / questions.length) * 100} />
          </div>
          {q ? (
            <section className="card col gap-l" style={{ padding: 28, boxShadow: "var(--sh-l)" }}>
              <span className="xs mut">گزینهٔ درست را انتخاب کنید</span>
              <p className={cx(isLatin(q.prompt) && "lat ltr")} style={{ fontSize: 22, lineHeight: 1.6, textAlign: isLatin(q.prompt) ? "left" : "start", color: "var(--ink)" }}>
                {q.prompt}
              </p>
              <div className="opts" style={{ ["--c" as string]: 2 }} role="radiogroup" aria-label={`گزینه‌های سؤال ${fa(i + 1)}`}>
                {q.choices.map((c) => (
                  <button key={c.id} type="button" role="radio" aria-checked={answers[q.id] === c.id} className={cx("opt-c", answers[q.id] === c.id && "on")} onClick={() => setAnswers((a) => ({ ...a, [q.id]: c.id }))}>
                    <span className="rad" />
                    <span className={cx(isLatin(c.text) && "lat ltr")} style={{ fontSize: 16 }}>
                      {c.text}
                    </span>
                  </button>
                ))}
              </div>
              <div className="row between">
                <button type="button" className="btn sec" disabled={i === 0} onClick={() => setI((n) => Math.max(0, n - 1))}>
                  <Icon name="arrowR" />
                  قبلی
                </button>
                {i < questions.length - 1 ? (
                  <button type="button" className="btn pri" onClick={() => setI((n) => n + 1)}>
                    بعدی
                    <Icon name="arrowL" />
                  </button>
                ) : (
                  <button type="button" className="btn pri" disabled={busy || isStaff} onClick={() => void submit()}>
                    {answered < questions.length ? `${fa(questions.length - answered)} سؤال بی‌پاسخ` : "ارسال و ذخیرهٔ سطح"}
                  </button>
                )}
              </div>
            </section>
          ) : null}
          <div className="col gap-s">
            <span className="xs mut">نقشهٔ سؤال‌ها · پاسخ‌داده‌ها پررنگ‌اند</span>
            <div className="row wrap-r gap-xs">
              {questions.map((x, n) => (
                <button key={x.id} type="button" className={cx("btn xs ic", n === i ? "dark" : answers[x.id] ? "soft" : "sec")} onClick={() => setI(n)} aria-label={`سؤال ${fa(n + 1)}${answers[x.id] ? " (پاسخ داده شد)" : ""}`} aria-current={n === i ? "step" : undefined}>
                  {fa(n + 1)}
                </button>
              ))}
            </div>
          </div>
          {latest && preview ? (
            <button type="button" className="lnk sm" style={{ alignSelf: "flex-start" }} onClick={() => setPreview(false)}>
              بازگشت به نتیجه
            </button>
          ) : null}
        </div>
      )}
    </DashShell>
  );
}
