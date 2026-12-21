"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { CANDO, canDo } from "@components/site/blocks";
import { Bar, Empty, Icon, LoadingCards, Lvl, PageHead, cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { hasStaffAccess } from "@lib/utils";
import { useAction, useApi } from "@lib/useApi";
import type { PlacementAttemptItem, PlacementTestDetail, PlacementTestSummary } from "@models/index";
import { useAppSelector } from "@store/index";

const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const KEY = "tobe.placement.answers";

function Result({ attempt, again }: { attempt: PlacementAttemptItem; again?: () => void }) {
  const { t, fmtDayDate } = useI18n();
  const level = attempt.recommendedLevel ?? "";
  const base = level.replace("+", "").replace("Pre-", "");
  const idx = CANDO.findIndex(([l]) => l === base);
  const name = idx >= 0 ? t(CANDO[idx][1]) : "";
  const can = canDo(level);
  return (
    <div className="card flex flex-col gap-6" style={{ maxWidth: 760, marginInline: "auto", width: "100%" }}>
      <div className="flex flex-col gap-2" style={{ alignItems: "center", textAlign: "center" }}>
        <span className="xs mut">{t("ptest.yourLevel")}</span>
        <Lvl level={level} large />
        <h1 className="h1">
          {name ? `${name} · ` : ""}
          <span className="lat">{level || "—"}</span>
        </h1>
        {can ? <p className="lead" style={{ textAlign: "center" }}>{t(can)}</p> : null}
        {attempt.rawScore != null && attempt.totalQuestions ? (
          <span className="sm mut">
            {t("ptest.score", { right: attempt.rawScore, total: attempt.totalQuestions })} · {attempt.completedAt ? fmtDayDate(attempt.completedAt) : ""}
          </span>
        ) : null}
      </div>
      <div className="ladder" style={{ gridTemplateColumns: "repeat(6,minmax(0,1fr))", gap: 6 }} aria-hidden="true">
        {CANDO.map(([l], i) => (
          <div key={l} className="flex flex-col gap-1" style={{ alignItems: "center" }}>
            <span style={{ height: 16 + i * 10, width: "100%", borderRadius: 6, background: i === idx ? "var(--teal)" : i < idx ? "var(--teal-1)" : "var(--line-2)" }} />
            <span className={cx("lat xs", i === idx ? "b" : "mut")}>{l}</span>
          </div>
        ))}
      </div>
      <div className="note navy">
        <Icon name="info" />
        <span className="sm">{t("ptest.resultNote")}</span>
      </div>
      <div className="flex items-center flex-wrap gap-2" style={{ justifyContent: "center" }}>
        <Link className="btn pri" href={base ? `/courses?level=${encodeURIComponent(base)}` : "/courses"}>
          {base ? t("ptest.coursesFor", { level: base }) : t("ptest.suitableCourses")}
        </Link>
        <Link className="btn sec" href="/dashboard">
          {t("ptest.home")}
        </Link>
        {again ? (
          <button type="button" className="btn ghost" onClick={again}>
            {t("ptest.viewTest")}
          </button>
        ) : null}
      </div>
    </div>
  );
}

/** Online placement test: one question per screen, question map, then a CEFR recommendation. */
export default function DashboardPlacementPage() {
  const { t } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const isStaff = hasStaffAccess(role);
  const list = useApi<PlacementTestSummary[]>("Placement", { id: "placement-list" });
  const publishedTests = (list.data ?? []).filter((test) => test.isPublished);
  const [selectedId, setSelectedId] = useState<number>();
  const testId = publishedTests.find((test) => test.id === selectedId)?.id ?? publishedTests[0]?.id;

  return (
    <DashShell title={t("ptest.title")} back="/dashboard">
      {isStaff ? (
        <div className="note navy flex items-center gap-3 flex-wrap">
          <Icon name="info" />
          <span className="sm min-w-0 flex-1">{t("ptest.staffNote")}</span>
          <Link className="btn sec sm" href="/dashboard/placement/admit">{t("ptest.admit")}</Link>
        </div>
      ) : null}
      {publishedTests.length > 1 ? (
        <label className="fld" style={{ maxWidth: 820, width: "100%", marginInline: "auto" }}>
          <span className="lbl">{t("ptest.chooseTest")}</span>
          <select className="inp" value={testId ?? ""} onChange={(event) => setSelectedId(Number(event.target.value))}>
            {publishedTests.map((test) => <option key={test.id} value={test.id}>{test.title}</option>)}
          </select>
        </label>
      ) : null}
      {list.error ? <div className="note bad" role="alert">{list.error}</div> : list.isLoading ? (
        <LoadingCards n={2} h={200} />
      ) : (
        <PlacementTestSession key={testId ?? "none"} testId={testId} isStaff={isStaff} />
      )}
    </DashShell>
  );
}

function PlacementTestSession({ testId, isStaff }: { testId?: number; isStaff: boolean }) {
  const { t, num } = useI18n();
  const detail = useApi<PlacementTestDetail>(testId ? `Placement/${testId}` : null, { id: `placement-${testId}` });
  const mine = useApi<PlacementAttemptItem[]>("Placement/attempts/mine", { id: "placement-mine" });
  const { run, busy } = useAction();
  const [answers, setAnswers] = useState<Record<number, number>>({});
  const [i, setI] = useState(0);
  const [preview, setPreview] = useState(false);
  const [storageLoaded, setStorageLoaded] = useState(false);

  const questions = useMemo(() => detail.data?.questions ?? [], [detail.data]);
  const latest = (mine.data ?? []).find((a) => a.completedAt && a.recommendedLevel && (!testId || a.testId === testId)) ?? null;

  // Keep answers across reloads until the test is sent.
  useEffect(() => {
    try {
      const raw = window.sessionStorage.getItem(`${KEY}.${testId}`);
      if (raw) setAnswers(JSON.parse(raw) as Record<number, number>);
    } catch {
      /* ignore */
    } finally {
      setStorageLoaded(true);
    }
  }, [testId]);
  useEffect(() => {
    try {
      if (testId && storageLoaded && !latest) window.sessionStorage.setItem(`${KEY}.${testId}`, JSON.stringify(answers));
    } catch {
      /* ignore */
    }
  }, [answers, testId, storageLoaded, latest]);

  async function submit() {
    if (!testId) return;
    const missing = questions.findIndex((q) => !answers[q.id]);
    if (missing >= 0) {
      setI(missing);
      return;
    }
    const r = await run<PlacementAttemptItem>(`Placement/${testId}/attempts`, "POST", { answers: questions.map((q) => ({ questionId: q.id, choiceId: answers[q.id] })) }, t("ptest.submitted"));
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
    <>
      {mine.error || detail.error ? <div className="note bad" role="alert">{mine.error || detail.error}</div> : mine.isLoading || !storageLoaded ? (
        <LoadingCards n={2} h={200} />
      ) : latest && !preview && !isStaff ? (
        <Result attempt={latest} />
      ) : !testId || !detail.data ? (
        detail.isLoading ? (
          <LoadingCards n={1} h={260} />
        ) : (
          <Empty icon="target" title={t("ptest.noneT")} text={t("ptest.noneS")} action={<Link className="btn pri" href="/placement-request">{t("ptest.request")}</Link>} />
        )
      ) : questions.length === 0 ? (
        <Empty icon="target" title={t("ptest.noQuestions")} />
      ) : (
        <div className="flex flex-col gap-6" style={{ maxWidth: 820, marginInline: "auto", width: "100%" }}>
          <PageHead title={detail.data.title} sub={t("ptest.sub")} />
          <div className="flex flex-col gap-2">
            <div className="flex items-center gap-3 justify-between">
              <b className="h3">{t("ptest.title")}</b>
              <span className="sm mut tabular-nums">
                {t("ptest.progress", { n: i + 1, total: questions.length })}
              </span>
            </div>
            <Bar value={((i + 1) / questions.length) * 100} />
          </div>
          {q ? (
            <section className="card flex flex-col gap-6" style={{ padding: 28, boxShadow: "var(--sh-l)" }}>
              <span className="xs mut">{t("ptest.pick")}</span>
              <p className={cx(isLatin(q.prompt) && "lat ltr")} style={{ fontSize: 22, lineHeight: 1.6, textAlign: isLatin(q.prompt) ? "left" : "start", color: "var(--ink)" }}>
                {q.prompt}
              </p>
              <div className="opts" style={{ ["--c" as string]: 2 }} role="radiogroup" aria-label={t("ptest.choicesOf", { n: i + 1 })}>
                {q.choices.map((c) => (
                  <button key={c.id} type="button" role="radio" aria-checked={answers[q.id] === c.id} className={cx("opt-c", answers[q.id] === c.id && "on")} onClick={() => setAnswers((a) => ({ ...a, [q.id]: c.id }))}>
                    <span className="rad" />
                    <span className={cx(isLatin(c.text) && "lat ltr")} style={{ fontSize: 16 }}>
                      {c.text}
                    </span>
                  </button>
                ))}
              </div>
              <div className="flex items-center gap-3 justify-between">
                <button type="button" className="btn sec" disabled={i === 0} onClick={() => setI((n) => Math.max(0, n - 1))}>
                  <Icon name="arrowR" />
                  {t("ptest.prev")}
                </button>
                {i < questions.length - 1 ? (
                  <button type="button" className="btn pri" onClick={() => setI((n) => n + 1)}>
                    {t("ptest.next")}
                    <Icon name="arrowL" />
                  </button>
                ) : (
                  <button type="button" className="btn pri" disabled={busy || isStaff} onClick={() => void submit()}>
                    {answered < questions.length ? t("ptest.unanswered", { count: questions.length - answered }) : t("ptest.send")}
                  </button>
                )}
              </div>
            </section>
          ) : null}
          <div className="flex flex-col gap-2">
            <span className="xs mut">{t("ptest.map")}</span>
            <div className="flex items-center flex-wrap gap-1">
              {questions.map((x, n) => (
                <button key={x.id} type="button" className={cx("btn xs ic", n === i ? "dark" : answers[x.id] ? "soft" : "sec")} onClick={() => setI(n)} aria-label={t(answers[x.id] ? "ptest.questionNAnswered" : "ptest.questionN", { n: n + 1 })} aria-current={n === i ? "step" : undefined}>
                  {num(n + 1)}
                </button>
              ))}
            </div>
          </div>
          {latest && preview ? (
            <button type="button" className="lnk sm" style={{ alignSelf: "flex-start" }} onClick={() => setPreview(false)}>
              {t("ptest.backToResult")}
            </button>
          ) : null}
        </div>
      )}
    </>
  );
}
