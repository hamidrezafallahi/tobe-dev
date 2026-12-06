"use client";

import { useEffect, useState, type FormEvent } from "react";

import ResponsiveList from "@components/ui/ResponsiveList";
import DashShell from "@components/shell/DashShell";
import { Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Switch, cx } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type AdminTest = { id: number; title: string; isPublished: boolean; questionCount: number; attemptCount: number };
type AdminChoice = { id: number; text: string; isCorrect: boolean; sortOrder: number };
type AdminQuestion = { id: number; prompt: string; sortOrder: number; choices: AdminChoice[] };
type AdminDetail = { id: number; title: string; isPublished: boolean; attemptCount: number; questions: AdminQuestion[] };
type Draft = { id?: number; prompt: string; choices: Array<{ text: string; isCorrect: boolean }> };

const MAX_CHOICES = 6;
const emptyDraft = (): Draft => ({ prompt: "", choices: [0, 1, 2, 3].map((i) => ({ text: "", isCorrect: i === 0 })) });

/** Staff create placement tests and add, edit, reorder or remove their multiple-choice questions. */
export default function PlacementManagePage() {
  const { t, num } = useI18n();
  const role = useAppSelector((s) => s.auth.role);
  const staff = hasStaffAccess(role);
  const tests = useApi<AdminTest[]>(staff ? "Placement/admin" : null, { id: "placement-admin" });
  const [testId, setTestId] = useState<number | null>(null);
  const detail = useApi<AdminDetail>(testId ? `Placement/admin/${testId}` : null, { id: `placement-admin-${testId}` });
  const { run, busy } = useAction();
  const [newTitle, setNewTitle] = useState("");
  const [head, setHead] = useState<{ title: string; isPublished: boolean } | null>(null);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [data, setData] = useState<AdminDetail | null>(null);

  useEffect(() => {
    if (detail.data && detail.data.id === testId) {
      setData(detail.data);
      setHead({ title: detail.data.title, isPublished: detail.data.isPublished });
    }
  }, [detail.data, testId]);

  /** Every edit answers with the whole test; show it and refresh the list's counts. */
  function apply(next: AdminDetail | undefined) {
    if (!next) return;
    setData(next);
    setHead({ title: next.title, isPublished: next.isPublished });
    void tests.refetch();
  }

  async function createTest(e: FormEvent) {
    e.preventDefault();
    if (!newTitle.trim()) return;
    const r = await run<AdminDetail>("Placement/admin", "POST", { title: newTitle.trim() }, t("placementAdmin.saved"));
    if (r.ok && r.data) {
      setNewTitle("");
      void tests.refetch();
      setTestId(r.data.id);
      apply(r.data);
    }
  }

  async function saveTest(e: FormEvent) {
    e.preventDefault();
    if (!data || !head) return;
    const r = await run<AdminDetail>(`Placement/admin/${data.id}`, "PUT", head, t("placementAdmin.saved"));
    if (r.ok) apply(r.data);
  }

  async function deleteTest() {
    if (!data || !window.confirm(t("placementAdmin.deleteTestQ", { title: data.title }))) return;
    const r = await run(`Placement/admin/${data.id}`, "DELETE", undefined, t("placementAdmin.deleted"));
    if (r.ok) {
      setTestId(null);
      setData(null);
      void tests.refetch();
    }
  }

  async function saveQuestion(e: FormEvent) {
    e.preventDefault();
    if (!data || !draft) return;
    const body = { prompt: draft.prompt.trim(), choices: draft.choices.map((c) => ({ text: c.text.trim(), isCorrect: c.isCorrect })) };
    const r = draft.id
      ? await run<AdminDetail>(`Placement/admin/questions/${draft.id}`, "PUT", body, t("placementAdmin.saved"))
      : await run<AdminDetail>(`Placement/admin/${data.id}/questions`, "POST", body, t("placementAdmin.saved"));
    if (r.ok) {
      apply(r.data);
      setDraft(null);
    }
  }

  async function deleteQuestion(q: AdminQuestion) {
    if (!window.confirm(t("placementAdmin.deleteQ"))) return;
    const r = await run<AdminDetail>(`Placement/admin/questions/${q.id}`, "DELETE", undefined, t("placementAdmin.deleted"));
    if (r.ok) apply(r.data);
  }

  async function move(index: number, by: -1 | 1) {
    if (!data) return;
    const ids = data.questions.map((q) => q.id);
    const j = index + by;
    if (j < 0 || j >= ids.length) return;
    [ids[index], ids[j]] = [ids[j], ids[index]];
    const r = await run<AdminDetail>(`Placement/admin/${data.id}/order`, "PUT", { questionIds: ids });
    if (r.ok) apply(r.data);
  }

  const setChoice = (i: number, patch: Partial<{ text: string; isCorrect: boolean }>) =>
    draft &&
    setDraft({
      ...draft,
      choices: draft.choices.map((c, k) => (patch.isCorrect ? { ...c, isCorrect: k === i, ...(k === i ? patch : {}) } : k === i ? { ...c, ...patch } : c)),
    });

  const editor = draft ? (
    <form className="card flex flex-col gap-4" onSubmit={(e) => void saveQuestion(e)} style={{ borderColor: "var(--teal)" }}>
      <b className="h3">{draft.id ? t("placementAdmin.editQuestion") : t("placementAdmin.addQuestion")}</b>
      <Field label={t("placementAdmin.prompt")}>
        <textarea className="inp" dir="auto" rows={2} maxLength={1000} required value={draft.prompt} onChange={(e) => setDraft({ ...draft, prompt: e.target.value })} />
      </Field>
      <div className="flex flex-col gap-2" role="radiogroup" aria-label={t("placementAdmin.correct")}>
        <b className="sm">{t("placementAdmin.choices")}</b>
        <span className="xs mut">{t("placementAdmin.choicesHint")}</span>
        {draft.choices.map((c, i) => (
          <div key={i} className="flex items-center gap-2">
            <label className="flex items-center gap-1 sm" style={{ whiteSpace: "nowrap" }}>
              <input type="radio" name="correct" checked={c.isCorrect} onChange={() => setChoice(i, { isCorrect: true })} />
              {t("placementAdmin.correct")}
            </label>
            <input
              className="inp min-w-0 flex-1"
              dir="auto"
              maxLength={500}
              aria-label={t("placementAdmin.choice", { n: num(i + 1) })}
              placeholder={t("placementAdmin.choice", { n: num(i + 1) })}
              value={c.text}
              onChange={(e) => setChoice(i, { text: e.target.value })}
            />
            <button
              type="button"
              className="btn ghost sm ic"
              aria-label={t("placementAdmin.removeChoice")}
              disabled={draft.choices.length <= 2}
              onClick={() => {
                const rest = draft.choices.filter((_, k) => k !== i);
                if (c.isCorrect && rest.length) rest[0] = { ...rest[0], isCorrect: true };
                setDraft({ ...draft, choices: rest });
              }}
            >
              <Icon name="x" size="s" />
            </button>
          </div>
        ))}
        <button
          type="button"
          className="btn ghost sm"
          style={{ alignSelf: "flex-start" }}
          disabled={draft.choices.length >= MAX_CHOICES}
          onClick={() => setDraft({ ...draft, choices: [...draft.choices, { text: "", isCorrect: false }] })}
        >
          <Icon name="plus" size="s" />
          {t("placementAdmin.addChoice")}
        </button>
      </div>
      <div className="flex items-center gap-2" style={{ justifyContent: "flex-end" }}>
        <button type="button" className="btn ghost" onClick={() => setDraft(null)}>
          {t("placementAdmin.cancel")}
        </button>
        <button type="submit" className="btn pri" disabled={busy}>
          {t("placementAdmin.saveQuestion")}
        </button>
      </div>
    </form>
  ) : null;

  return (
    <DashShell title={t("placementAdmin.title")}>
      <PageHead title={t("placementAdmin.title")} sub={t("placementAdmin.sub")} />
      {!staff ? null : tests.isLoading ? (
        <LoadingCards n={2} h={160} />
      ) : tests.error ? (
        <ErrorNote text={t("placementAdmin.loadError")} onRetry={() => void tests.refetch()} />
      ) : (
        <div className="grid grid-cols-1 items-start gap-5 sm:gap-6 desktop:gap-8 desktop:grid-cols-[var(--aside,360px)_minmax(0,1fr)] max-desktop:[&>[data-sticky-aside]]:static" style={{ ["--aside" as string]: "300px" }}>
          <aside className={cx("card s flex flex-col gap-2", testId !== null && "dt-only")}>
            <form className="flex items-center gap-1" onSubmit={(e) => void createTest(e)}>
              <input className="inp min-w-0 flex-1" maxLength={200} placeholder={t("placementAdmin.newTestName")} aria-label={t("placementAdmin.newTestName")} value={newTitle} onChange={(e) => setNewTitle(e.target.value)} />
              <button type="submit" className="btn pri sm" disabled={busy || !newTitle.trim()}>
                <Icon name="plus" size="s" />
                {t("placementAdmin.create")}
              </button>
            </form>
            {(tests.data ?? []).map((x) => (
              <button
                key={x.id}
                type="button"
                className="flex flex-col gap-3"
                onClick={() => {
                  setTestId(x.id);
                  setDraft(null);
                }}
                style={{ padding: 10, borderRadius: 10, textAlign: "start", gap: 2, background: testId === x.id ? "var(--teal-1)" : undefined }}
                aria-current={testId === x.id ? "true" : undefined}
              >
                <span className="flex items-center justify-between gap-2">
                  <b className="sm">{x.title}</b>
                  {x.isPublished ? <Pill tone="ok">{t("placementAdmin.published")}</Pill> : <Pill>{t("placementAdmin.draft")}</Pill>}
                </span>
                <span className="xs mut">
                  {t("placementAdmin.questions", { count: x.questionCount })} · {t("placementAdmin.attempts", { count: x.attemptCount })}
                </span>
              </button>
            ))}
            {(tests.data ?? []).length === 0 ? <p className="sm mut">{t("placementAdmin.empty")}</p> : null}
          </aside>

          {!testId ? (
            <Empty icon="target" title={t("placementAdmin.title")} text={t("placementAdmin.scoringNote")} />
          ) : !data || !head || data.id !== testId ? (
            <LoadingCards n={1} h={320} />
          ) : (
            <div className="flex flex-col gap-4" style={{ minWidth: 0 }}>
              <button type="button" className="btn ghost sm m-only" style={{ alignSelf: "flex-start" }} onClick={() => setTestId(null)}>
                <Icon name="arrowR" size="s" />
                {t("placementAdmin.back")}
              </button>
              <form className="card flex flex-col gap-4" onSubmit={(e) => void saveTest(e)}>
                <Field label={t("placementAdmin.newTestName")}>
                  <input className="inp" maxLength={200} required value={head.title} onChange={(e) => setHead({ ...head, title: e.target.value })} />
                </Field>
                <div className="flex items-center justify-between flex-wrap gap-4">
                  <div className="flex items-center gap-2">
                    <Switch on={head.isPublished} onChange={(v) => setHead({ ...head, isPublished: v })} label={t("placementAdmin.publish")} />
                    <span className="sm">{t("placementAdmin.publish")}</span>
                  </div>
                  <div className="flex items-center gap-2">
                    <button type="button" className="btn ghost danger" disabled={busy} onClick={() => void deleteTest()}>
                      <Icon name="trash" size="s" />
                      {t("placementAdmin.deleteTest")}
                    </button>
                    <button type="submit" className="btn pri" disabled={busy}>
                      {t("placementAdmin.saveTest")}
                    </button>
                  </div>
                </div>
                <span className="xs mut">{t("placementAdmin.scoringNote")}</span>
                {data.attemptCount > 0 ? <span className="xs mut">{t("placementAdmin.editedNote", { count: data.attemptCount })}</span> : null}
              </form>

              <div className="flex items-center gap-3 justify-between">
                <b className="h3">{t("placementAdmin.questions", { count: data.questions.length })}</b>
                <button type="button" className="btn sec sm" disabled={Boolean(draft && !draft.id)} onClick={() => setDraft(emptyDraft())}>
                  <Icon name="plus" size="s" />
                  {t("placementAdmin.addQuestion")}
                </button>
              </div>
              {draft && !draft.id ? editor : null}
              {data.questions.length === 0 ? <p className="sm mut">{t("placementAdmin.noQuestions")}</p> : null}
              <ol className="flex flex-col gap-2" style={{ listStyle: "none", padding: 0, margin: 0 }}>
                <ResponsiveList inList resetKey={String(testId)}>{data.questions.map((q, i) =>
                  draft?.id === q.id ? (
                    <li key={q.id}>{editor}</li>
                  ) : (
                    <li key={q.id} className="card s flex flex-col gap-2">
                      <div className="flex items-center justify-between gap-2" style={{ alignItems: "flex-start" }}>
                        <b dir="auto" style={{ minWidth: 0 }}>
                          {num(i + 1)}. {q.prompt}
                        </b>
                        <div className="flex items-center gap-1" style={{ flexShrink: 0 }}>
                          <button type="button" className="btn ghost sm ic" aria-label={t("placementAdmin.up")} disabled={busy || i === 0} onClick={() => void move(i, -1)}>
                            <Icon name="chevU" size="s" />
                          </button>
                          <button type="button" className="btn ghost sm ic" aria-label={t("placementAdmin.down")} disabled={busy || i === data.questions.length - 1} onClick={() => void move(i, 1)}>
                            <Icon name="chevD" size="s" />
                          </button>
                          <button
                            type="button"
                            className="btn ghost sm"
                            onClick={() => setDraft({ id: q.id, prompt: q.prompt, choices: q.choices.map((c) => ({ text: c.text, isCorrect: c.isCorrect })) })}
                          >
                            {t("placementAdmin.edit")}
                          </button>
                          <button type="button" className="btn ghost sm ic danger" aria-label={t("placementAdmin.delete")} disabled={busy} onClick={() => void deleteQuestion(q)}>
                            <Icon name="trash" size="s" />
                          </button>
                        </div>
                      </div>
                      <ul className="flex items-center flex-wrap gap-1" style={{ listStyle: "none", padding: 0, margin: 0 }}>
                        {q.choices.map((c) => (
                          <li key={c.id} className={cx("chip", c.isCorrect && "on")} dir="auto" style={{ height: "auto", minHeight: 32, whiteSpace: "normal" }}>
                            {c.isCorrect ? <Icon name="check" size="s" /> : null}
                            {c.text}
                          </li>
                        ))}
                      </ul>
                    </li>
                  )
                )}</ResponsiveList>
              </ol>
            </div>
          )}
        </div>
      )}
    </DashShell>
  );
}
