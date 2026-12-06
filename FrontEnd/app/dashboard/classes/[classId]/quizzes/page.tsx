"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useState, type FormEvent } from "react";

import QuestionEditor, { emptyMcq, questionBody, questionErrorKey, type DraftQuestion } from "@components/learn/QuestionEditor";
import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, Kpi, LoadingCards, Pill, Tabs, cx } from "@components/ui/kit";
import { Modal } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { isTrueFalseType, type ClassQuizDetail, type ClassQuizSummary, type MyQuizAttempt, type QuestionBankItem } from "@models/index";
import type { QuizResults } from "@models/redesign";
import { useAppSelector } from "@store/index";

type ClassInfo = { id: number; title: string; level?: string };
type BuilderTab = "questions" | "results";
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);

/* ─── Student: take a quiz ─────────────────────────────────────────── */
function TakeQuiz({ quizId }: { quizId: number }) {
  const { t, num, fmtDayDate } = useI18n();
  const detail = useApi<ClassQuizDetail>(`Quizzes/${quizId}`, { id: `quiz-${quizId}` });
  const mine = useApi<MyQuizAttempt>(`Quizzes/${quizId}/attempts/mine`, { id: `quiz-mine-${quizId}` });
  const { run, busy } = useAction();
  const [answers, setAnswers] = useState<Record<number, number>>({});
  const quiz = detail.data;
  const attempt = mine.data?.exists ? mine.data.attempt : null;
  const questions = quiz?.questions ?? [];
  const left = questions.filter((q) => !answers[q.id]).length;

  async function submit() {
    if (left) return;
    const r = await run(`Quizzes/${quizId}/attempts`, "POST", { answers: questions.map((q) => ({ questionId: q.id, choiceId: answers[q.id] })) }, t("quizPage.submitted"));
    if (r.ok) void mine.refetch();
  }

  if (detail.isLoading || mine.isLoading) return <LoadingCards n={1} h={260} />;
  if (!quiz) return <ErrorNote text={detail.error} onRetry={() => void detail.refetch()} />;
  if (attempt?.completedAt) {
    const p = attempt.maxScore ? Math.round(((attempt.score ?? 0) / attempt.maxScore) * 100) : 0;
    return (
      <section className="card flex flex-col gap-4" style={{ alignItems: "center", textAlign: "center" }}>
        <span className={cx("ico l", p >= 70 ? "ok" : "warn")} style={{ width: 64, height: 64, borderRadius: "50%" }}>
          <Icon name={p >= 70 ? "check" : "info"} size="l" />
        </span>
        <b className={cx("h2", isLatin(quiz.title) && "lat")}>{quiz.title}</b>
        <b className="h-xl tabular-nums" style={{ fontSize: 36 }}>
          {num(attempt.score ?? 0)} <small className="sm mut">{t("quizPage.outOf", { count: attempt.maxScore ?? quiz.maxScore })}</small>
        </b>
        <span className="sm mut">
          {t("quizPage.correctOf", { correct: attempt.correctCount ?? 0, total: attempt.totalQuestions ?? questions.length, date: fmtDayDate(attempt.completedAt) })}
        </span>
        <p className="xs mut">{t("quizPage.once")}</p>
      </section>
    );
  }
  return (
    <section className="card flex flex-col gap-6">
      <div className="flex items-center justify-between flex-wrap gap-2">
        <b className={cx("h2", isLatin(quiz.title) && "lat ltr")}>{quiz.title}</b>
        <span className="sm mut tabular-nums">
          {t("quizPage.meta", { count: questions.length, max: quiz.maxScore })}
        </span>
      </div>
      {questions.map((q, i) => (
        <fieldset key={q.id} className="flex flex-col gap-2" style={{ border: 0, padding: 0, margin: 0 }}>
          <legend className={cx("m6", isLatin(q.prompt) && "lat ltr")} style={{ fontSize: 16, textAlign: isLatin(q.prompt) ? "left" : "start", width: "100%", marginBottom: 8 }}>
            <span className="tabular-nums mut">{num(i + 1)}. </span>
            {q.prompt}
          </legend>
          <div className="opts" style={{ ["--c" as string]: isTrueFalseType(q.type) ? 2 : 2 }}>
            {q.choices.map((c) => (
              <button key={c.id} type="button" role="radio" aria-checked={answers[q.id] === c.id} className={cx("opt-c", answers[q.id] === c.id && "on")} onClick={() => setAnswers((a) => ({ ...a, [q.id]: c.id }))}>
                <span className="rad" />
                <span className={cx(isLatin(c.text) && "lat ltr")}>{c.text}</span>
              </button>
            ))}
          </div>
        </fieldset>
      ))}
      <div className="flex items-center justify-between flex-wrap gap-2">
        <span className="sm mut">{left ? t("quizPage.unanswered", { count: left }) : t("quizPage.allAnswered")}</span>
        <button type="button" className="btn pri" disabled={busy || left > 0} onClick={() => void submit()}>
          {t("quizPage.send")}
        </button>
      </div>
    </section>
  );
}

/* ─── Teacher: results ─────────────────────────────────────────────── */
function Results({ quizId }: { quizId: number }) {
  const { t, num, pct, fmtDayDate } = useI18n();
  const { data, isLoading, error, refetch } = useApi<QuizResults>(`Quizzes/${quizId}/results`, { id: `quiz-results-${quizId}` });
  if (isLoading) return <LoadingCards n={1} h={160} />;
  if (error || !data) return <ErrorNote text={error} onRetry={() => void refetch()} />;
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-3">
        <Kpi label={t("quizPage.done")} value={t("quizPage.doneOf", { done: data.completedCount, total: data.studentCount })} icon="checkC" tone="ok" />
        <Kpi label={t("quizPage.classAvg")} value={data.averagePercent == null ? "—" : pct(Math.round(data.averagePercent))} icon="chart" tone="navy" />
        <Kpi label={t("quizPage.notTaken")} value={num(data.notTaken.length)} icon="clock" tone={data.notTaken.length ? "warn" : ""} />
      </div>
      <DataTable
        rows={data.rows}
        rowKey={(r) => r.studentUserId}
        empty={<p className="sm mut">{t("quizPage.noneYet")}</p>}
        columns={[
          {
            header: t("quizPage.colStudent"),
            cell: (r) => (
              <span className="flex items-center gap-2">
                <Av name={r.studentName} size="s" />
                <b className="sm">{r.studentName}</b>
              </span>
            ),
          },
          { header: t("quizPage.colScore"), cell: (r) => <b className="tabular-nums">{t("quizPage.scoreOf", { score: r.score ?? 0, max: data.maxScore })}</b> },
          { header: t("quizPage.colCorrect"), cell: (r) => <span className="tabular-nums">{num(r.correctCount ?? 0)}/{num(r.totalQuestions ?? 0)}</span> },
          { header: t("quizPage.colDate"), cell: (r) => <span className="xs mut">{r.completedAt ? fmtDayDate(r.completedAt) : "—"}</span> },
        ]}
      />
      {data.notTaken.length ? (
        <div className="card s flex flex-col gap-2">
          <b className="sm">{t("quizPage.notTakenList")}</b>
          <div className="flex items-center flex-wrap gap-1">
            <ResponsiveList>{data.notTaken.map((s) => (
              <Pill key={s.studentUserId} tone="out">
                {s.studentName}
              </Pill>
            ))}</ResponsiveList>
          </div>
        </div>
      ) : null}
    </div>
  );
}

export default function ClassQuizzesPage() {
  const { t, num, pct } = useI18n();
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const { data: cls } = useApi<ClassInfo>(classId ? `Classes/${classId}` : null, { id: `class-${classId}` });
  const list = useApi<ClassQuizSummary[]>(classId ? `Quizzes?classId=${classId}` : null, { id: `quizzes-${classId}` });
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const detail = useApi<ClassQuizDetail>(canManage && selectedId ? `Quizzes/${selectedId}` : null, { id: `quiz-${selectedId}` });
  const bank = useApi<QuestionBankItem[]>(canManage ? (cls?.level ? `QuestionBank?level=${encodeURIComponent(cls.level)}` : "QuestionBank") : null, { id: `bank-${cls?.level ?? "all"}` });
  const { run, busy } = useAction();
  const [tab, setTab] = useState<BuilderTab>("questions");
  const [creating, setCreating] = useState<{ title: string; maxScore: string; q: DraftQuestion } | null>(null);
  const [adding, setAdding] = useState<DraftQuestion | null>(null);
  const [picking, setPicking] = useState<number[] | null>(null);
  const [error, setError] = useState("");

  const quizzes = useMemo(() => list.data ?? [], [list.data]);
  useEffect(() => {
    const fromUrl = Number(new URLSearchParams(window.location.search).get("quiz"));
    if (fromUrl) setSelectedId(fromUrl);
  }, []);
  useEffect(() => {
    if (!selectedId && quizzes.length) setSelectedId(quizzes[0].id);
  }, [quizzes, selectedId]);
  const selected = quizzes.find((q) => q.id === selectedId) ?? null;
  const quiz = detail.data;
  const usedBank = new Set((quiz?.questions ?? []).map((q) => q.bankItemId).filter(Boolean));
  const locked = Boolean(selected?.attemptCount);

  const refresh = () => {
    void list.refetch();
    void detail.refetch();
  };

  async function create(e: FormEvent) {
    e.preventDefault();
    if (!creating) return;
    const err = questionErrorKey(creating.q);
    if (!creating.title.trim() || err) return setError(t(err ?? "quizPage.titleEmpty"));
    const r = await run<ClassQuizDetail>("Quizzes", "POST", { classId, title: creating.title.trim(), maxScore: Number(creating.maxScore) || 10, isPublished: false, questions: [questionBody(creating.q)] }, t("quizPage.createdDraft"));
    if (r.ok) {
      setCreating(null);
      setError("");
      void list.refetch();
      if (r.data?.id) setSelectedId(r.data.id);
    }
  }
  async function addQuestion() {
    if (!adding || !selectedId) return;
    const err = questionErrorKey(adding);
    if (err) return setError(t(err));
    const r = await run(`Quizzes/${selectedId}/questions`, "POST", questionBody(adding), t("quizPage.added"));
    if (r.ok) {
      setAdding(null);
      setError("");
      refresh();
    }
  }
  async function removeQuestion(id: number) {
    if (!selectedId) return;
    const r = await run(`Quizzes/${selectedId}/questions/${id}`, "DELETE", undefined, t("quizPage.removed"));
    if (r.ok) refresh();
  }
  async function publish(on: boolean) {
    if (!selectedId) return;
    const r = await run(`Quizzes/${selectedId}/publish`, "PUT", { isPublished: on }, on ? t("quizPage.published") : t("quizPage.unpublished"));
    if (r.ok) refresh();
  }
  async function attachBank() {
    if (!picking?.length || !selectedId) return;
    const r = await run(`Quizzes/${selectedId}/questions/from-bank`, "POST", { bankItemIds: picking }, t("quizPage.bankAdded"));
    if (r.ok) {
      setPicking(null);
      refresh();
    }
  }

  return (
    <DashShell title={t("quizPage.title")} back={canManage ? "/dashboard" : `/dashboard/classes/${classId}/learn`}>
      <ClassHead classId={classId} active="quizzes" />
      {list.isLoading ? (
        <LoadingCards n={2} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : quizzes.length === 0 && !canManage ? (
        <Empty icon="quiz" title={t("quizPage.noneT")} text={t("quizPage.noneS")} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "320px" }}>
          <aside className="flex flex-col gap-2">
            <ResponsiveList>{quizzes.map((q) => (
              <button key={q.id} type="button" className="card s flex flex-col gap-1" onClick={() => { setSelectedId(q.id); setTab("questions"); }} style={{ textAlign: "start", ...(q.id === selectedId ? { borderColor: "var(--teal)", boxShadow: "0 0 0 1px var(--teal) inset" } : {}) }} aria-current={q.id === selectedId ? "true" : undefined}>
                <span className="flex items-center justify-between gap-2">
                  <b className={cx(isLatin(q.title) && "lat ltr")}>{q.title}</b>
                  {canManage ? q.isPublished ? <Pill tone="ok">{t("quizPage.publishedPill")}</Pill> : <Pill>{t("quizPage.draftPill")}</Pill> : null}
                </span>
                <span className="xs mut">
                  {t("quizPage.meta", { count: q.questionCount, max: q.maxScore })}
                  {canManage && q.attemptCount
                    ? `${t("quizPage.takers", { count: q.attemptCount })}${q.averagePercent != null ? t("quizPage.avg", { value: pct(Math.round(q.averagePercent)) }) : ""}`
                    : ""}
                </span>
              </button>
            ))}</ResponsiveList>
            {canManage ? (
              <>
                <button type="button" className="btn sec block" onClick={() => { setError(""); setCreating({ title: "", maxScore: "10", q: emptyMcq() }); }}>
                  <Icon name="plus" size="s" />
                  {t("quizPage.new")}
                </button>
                <Link className="lnk xs" href="/dashboard/question-bank">
                  {t("quizPage.bank")}
                </Link>
              </>
            ) : null}
          </aside>

          {!selectedId ? (
            <Empty icon="quiz" title={t("quizPage.noQuizT")} text={t("quizPage.noQuizS")} />
          ) : !canManage ? (
            <TakeQuiz quizId={selectedId} key={selectedId} />
          ) : (
            <section className="card flex flex-col gap-6">
              <div className="flex items-center justify-between flex-wrap gap-2">
                <div className="flex flex-col gap-3" style={{ gap: 0 }}>
                  <b className={cx("h2", quiz && isLatin(quiz.title) && "lat ltr")} style={{ textAlign: "start" }}>
                    {quiz?.title ?? selected?.title}
                  </b>
                  <span className="xs mut">{t("quizPage.autoGraded", { state: quiz?.isPublished ? t("quizPage.publishedPill") : t("quizPage.draftPill"), max: num(quiz?.maxScore ?? selected?.maxScore ?? 0) })}</span>
                </div>
                <div className="flex items-center gap-2 flex-wrap">
                  <button type="button" className="btn sec sm" disabled={locked} onClick={() => setPicking([])}>
                    <Icon name="layers" size="s" />
                    {t("quizPage.fromBank")}
                  </button>
                  {quiz?.isPublished ? (
                    <button type="button" className="btn sec sm" disabled={busy} onClick={() => void publish(false)}>
                      {t("quizPage.toDraft")}
                    </button>
                  ) : (
                    <button type="button" className="btn pri sm" disabled={busy || !quiz?.questions.length} onClick={() => void publish(true)}>
                      {t("quizPage.publish")}
                    </button>
                  )}
                </div>
              </div>
              <Tabs<BuilderTab>
                items={[
                  { value: "questions", label: t("quizPage.questions"), count: quiz?.questions.length },
                  { value: "results", label: t("quizPage.results"), count: selected?.attemptCount ?? undefined },
                ]}
                value={tab}
                onChange={setTab}
                label={t("quizPage.quiz")}
              />
              {tab === "results" ? (
                <Results quizId={selectedId} key={`r${selectedId}`} />
              ) : detail.isLoading ? (
                <LoadingCards n={2} h={100} />
              ) : (
                <>
                  {locked ? (
                    <div className="note warn">
                      <Icon name="info" />
                      <span className="sm">{t("quizPage.locked")}</span>
                    </div>
                  ) : null}
                  {(quiz?.questions ?? []).map((q, i) => (
                    <div key={q.id} className="flex flex-col gap-2" style={{ padding: 16, border: "1px solid var(--line-2)", borderRadius: 14 }}>
                      <div className="flex items-center gap-3 justify-between">
                        <span className="xs mut">
                          {t("quizPage.questionN", { n: i + 1, type: isTrueFalseType(q.type) ? t("qedit.tf") : t("qedit.mcq") })}
                          {q.bankItemId ? t("quizPage.fromBankTag") : ""}
                        </span>
                        {!locked ? (
                          <button type="button" className="btn ghost xs ic" aria-label={t("quizPage.removeQ", { n: i + 1 })} onClick={() => void removeQuestion(q.id)}>
                            <Icon name="trash" size="s" />
                          </button>
                        ) : null}
                      </div>
                      <p className={cx(isLatin(q.prompt) && "lat ltr")} style={{ textAlign: isLatin(q.prompt) ? "left" : "start", fontSize: 16 }}>
                        {q.prompt}
                      </p>
                      <div className="flex items-center flex-wrap gap-2">
                        {q.choices.map((c) => (
                          <span key={c.id} className="pill out" style={{ height: 30, fontSize: 13 }}>
                            <span className={cx(isLatin(c.text) && "lat ltr")}>{c.text}</span>
                          </span>
                        ))}
                      </div>
                    </div>
                  ))}
                  {adding ? (
                    <div className="flex flex-col gap-4" style={{ padding: 16, border: "1.5px dashed var(--teal)", borderRadius: 14 }}>
                      <QuestionEditor value={adding} onChange={setAdding} />
                      {error ? <span className="errmsg">{error}</span> : null}
                      <div className="flex items-center gap-2">
                        <button type="button" className="btn pri sm" disabled={busy} onClick={() => void addQuestion()}>
                          {t("quizPage.addQ")}
                        </button>
                        <button type="button" className="btn ghost sm" onClick={() => { setAdding(null); setError(""); }}>
                          {t("common.cancel")}
                        </button>
                      </div>
                    </div>
                  ) : !locked ? (
                    <button type="button" className="btn soft" onClick={() => { setError(""); setAdding(emptyMcq()); }}>
                      <Icon name="plus" size="s" />
                      {t("quizPage.newQ")}
                    </button>
                  ) : null}
                  <p className="xs mut">{t("quizPage.hiddenAnswer")}</p>
                </>
              )}
            </section>
          )}
        </div>
      )}

      <Modal
        open={creating !== null}
        onClose={() => setCreating(null)}
        title={t("quizPage.new")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setCreating(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="quiz-form" className="btn pri" disabled={busy}>
              {t("quizPage.makeDraft")}
            </button>
          </>
        }
      >
        {creating ? (
          <form id="quiz-form" className="flex flex-col gap-4" onSubmit={(e) => void create(e)}>
            <div className="fgrid">
              <Field label={t("quizPage.titleLabel")}>
                <input className="inp" value={creating.title} onChange={(e) => setCreating({ ...creating, title: e.target.value })} maxLength={200} placeholder="Unit 7 check" required />
              </Field>
              <Field label={t("quizPage.maxScore")}>
                <input className="inp tabular-nums" type="number" min={1} max={100} value={creating.maxScore} onChange={(e) => setCreating({ ...creating, maxScore: e.target.value })} required />
              </Field>
            </div>
            <b className="sm">{t("quizPage.firstQ")}</b>
            <QuestionEditor value={creating.q} onChange={(q) => setCreating({ ...creating, q })} />
            {error ? <span className="errmsg">{error}</span> : null}
          </form>
        ) : null}
      </Modal>

      <Modal
        open={picking !== null}
        onClose={() => setPicking(null)}
        title={`${t("quizPage.bankTitle")}${cls?.level ? t("quizPage.bankLevel", { level: cls.level }) : ""}`}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setPicking(null)}>
              {t("common.cancel")}
            </button>
            <button type="button" className="btn pri" disabled={busy || !picking?.length} onClick={() => void attachBank()}>
              {picking?.length ? t("quizPage.addN", { count: picking.length }) : t("quizPage.addNone")}
            </button>
          </>
        }
      >
        <div className="flex flex-col gap-1" style={{ maxHeight: 420, overflow: "auto" }}>
          {(bank.data ?? []).length === 0 ? (
            <p className="sm mut">
              {t("quizPage.bankEmpty")} <Link className="lnk" href="/dashboard/question-bank">{t("quizPage.bank")}</Link>
            </p>
          ) : null}
          <ResponsiveList>{(bank.data ?? []).map((b) => {
            const used = usedBank.has(b.id);
            const on = picking?.includes(b.id) ?? false;
            return (
              <label key={b.id} className={cx("opt-c", on && "on")} style={{ minHeight: 48, opacity: used ? 0.5 : 1 }}>
                <input type="checkbox" checked={on} disabled={used} onChange={() => setPicking((p) => (p ? (p.includes(b.id) ? p.filter((x) => x !== b.id) : [...p, b.id]) : [b.id]))} />
                <span className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                  <span className={cx("sm", isLatin(b.prompt) && "lat ltr")} style={{ textAlign: "start" }}>
                    {b.prompt}
                  </span>
                  <span className="xs mut">
                    {isTrueFalseType(b.type) ? t("qedit.tf") : t("qedit.mcq")} · {b.levelCode}
                    {used ? t("quizPage.inQuiz") : ""}
                  </span>
                </span>
              </label>
            );
          })}</ResponsiveList>
        </div>
      </Modal>
    </DashShell>
  );
}
