"use client";

import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Switch, cx } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { isSubmittedStatus, isTextSubmissionType, type AssignmentSubmissionItem, type ClassAssignmentItem } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassInfo = { id: number; title: string };
type Draft = { content: number; organization: number; language: number; score: number; feedback: string; rubric: boolean };
const CRITERIA: Array<[keyof Pick<Draft, "content" | "organization" | "language">, MessageKey]> = [
  ["content", "grade.content"],
  ["organization", "grade.organization"],
  ["language", "grade.language"],
];
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const waiting = (r: AssignmentSubmissionItem) => r.score == null && (isSubmittedStatus(r.status) || r.status === "Resubmitted" || r.status === 3);

/** Teacher: grade hand-ins one by one — list · submission · rubric/feedback with "save & next". */
export default function AssignmentGradePage() {
  const { t, num, fmtFullDate, fmtTime } = useI18n();
  const params = useParams<{ classId: string; assignmentId: string }>();
  const classId = Number(params?.classId ?? 0);
  const assignmentId = Number(params?.assignmentId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canGrade = hasStaffAccess(role) || role === "Teacher";
  const { data: cls } = useApi<ClassInfo>(classId ? `Classes/${classId}` : null, { id: `class-${classId}` });
  const list = useApi<ClassAssignmentItem[]>(classId ? `Assignments?classId=${classId}` : null, { id: `assignments-${classId}` });
  const queue = useApi<AssignmentSubmissionItem[]>(assignmentId && canGrade ? `Assignments/${assignmentId}/submissions` : null, { id: `queue-${assignmentId}` });
  const { run, busy } = useAction();
  const assignment = useMemo(() => (list.data ?? []).find((a) => a.id === assignmentId), [list.data, assignmentId]);
  const rows = useMemo(() => [...(queue.data ?? [])].sort((a, b) => Number(waiting(b)) - Number(waiting(a)) || (a.studentName ?? "").localeCompare(b.studentName ?? "")), [queue.data]);
  const [currentId, setCurrentId] = useState<number | null>(null);
  const current = rows.find((r) => r.id === currentId) ?? rows[0] ?? null;
  const max = assignment?.maxScore ?? 20;
  const [draft, setDraft] = useState<Draft | null>(null);

  useEffect(() => {
    if (!current) return setDraft(null);
    const rubric = current.rubricContent != null || (current.score == null && isTextSubmissionType(assignment?.submissionType));
    setDraft({
      content: current.rubricContent ?? Math.round(max * 0.8),
      organization: current.rubricOrganization ?? Math.round(max * 0.8),
      language: current.rubricLanguage ?? Math.round(max * 0.8),
      score: current.score ?? Math.round(max * 0.8),
      feedback: current.feedback ?? "",
      rubric,
    });
  }, [current?.id, current?.score, assignment?.submissionType, max]); // eslint-disable-line react-hooks/exhaustive-deps

  const total = draft ? (draft.rubric ? Math.round((draft.content + draft.organization + draft.language) / 3) : draft.score) : 0;
  const pending = rows.filter(waiting).length;
  const words = current?.bodyText?.trim() ? current.bodyText.trim().split(/\s+/).length : 0;

  async function grade(next: boolean) {
    if (!current || !draft) return;
    const body = draft.rubric
      ? { score: total, feedback: draft.feedback.trim() || null, rubricContent: draft.content, rubricOrganization: draft.organization, rubricLanguage: draft.language }
      : { score: draft.score, feedback: draft.feedback.trim() || null, rubricContent: null, rubricOrganization: null, rubricLanguage: null };
    const r = await run(`Assignments/${assignmentId}/submissions/${current.id}/grade`, "POST", body, t("grade.saved"));
    if (!r.ok) return;
    await queue.refetch();
    if (next) {
      const after = rows.filter((x) => x.id !== current.id && waiting(x));
      setCurrentId(after[0]?.id ?? current.id);
    }
  }


  return (
    <DashShell title={t("grade.shellTitle")} back={`/dashboard/classes/${classId}/assignments`}>
      <PageHead
        title={assignment?.title ?? t("grade.title")}
        latin={assignment ? isLatin(assignment.title) : false}
        sub={[
          cls?.title,
          assignment?.studentCount ? t("grade.handinsOf", { count: rows.length, total: assignment.studentCount }) : t("grade.handins", { count: rows.length }),
          t("grade.waitingN", { count: pending }),
          t("grade.maxScore", { max }),
        ]
          .filter(Boolean)
          .join(" · ")}
        crumbs={[[cls?.title ?? t("grade.crumbClass"), `/dashboard/classes/${classId}/modules`], [t("grade.crumbAssignments"), `/dashboard/classes/${classId}/assignments`], [t("grade.shellTitle")]]}
      />
      {!canGrade ? (
        <Empty icon="lock" title={t("grade.noAccess")} />
      ) : queue.isLoading ? (
        <LoadingCards n={2} h={220} />
      ) : queue.error ? (
        <ErrorNote text={queue.error} onRetry={() => void queue.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="inbox" title={t("grade.emptyT")} text={t("grade.emptyS")} />
      ) : (
        <>
          <div className="t-only" style={{ maxWidth: 420 }}>
            <Field label={t("grade.student")}>
              <select className="inp" value={current?.id ?? ""} onChange={(e) => setCurrentId(Number(e.target.value))}>
                {rows.map((r) => (
                  <option key={r.id} value={r.id}>
                    {r.studentName} · {r.score != null ? num(r.score) : waiting(r) ? t("grade.waiting") : "—"}
                  </option>
                ))}
              </select>
            </Field>
          </div>
          <div className="gradegrid">
            <aside className="card s flex flex-col gap-1 d-only">
              <b className="sm" style={{ padding: "4px 6px 8px" }}>
                {t("grade.handinsList")}
              </b>
              {rows.map((r) => (
                <button key={r.id} type="button" className="flex items-center gap-2" onClick={() => setCurrentId(r.id)} style={{ padding: 8, borderRadius: 10, background: current?.id === r.id ? "var(--teal-1)" : undefined, textAlign: "start" }} aria-current={current?.id === r.id ? "true" : undefined}>
                  <Av name={r.studentName ?? "?"} size="s" />
                  <span className="sm m6 min-w-0 flex-1" style={{ minWidth: 0, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {r.studentName}
                  </span>
                  {r.score != null ? <Pill tone="ok">{num(r.score)}</Pill> : r.isLate ? <Pill tone="bad">{t("grade.late")}</Pill> : <Pill tone="warn">{t("grade.waiting")}</Pill>}
                </button>
              ))}
              {assignment?.studentCount && assignment.studentCount > rows.length ? (
                <span className="xs mut" style={{ padding: "8px 6px 0" }}>
                  {t("grade.notSubmitted", { count: assignment.studentCount - rows.length })}
                </span>
              ) : null}
            </aside>

            {current ? (
              <article className="card flex flex-col gap-4" style={{ minWidth: 0 }}>
                <div className="flex items-center gap-2">
                  <Av name={current.studentName ?? "?"} />
                  <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0 }}>
                    <b>{current.studentName}</b>
                    <span className="xs mut">
                      {current.submittedAt ? t("grade.submittedAt", { date: fmtFullDate(current.submittedAt), time: fmtTime(current.submittedAt) }) : ""}
                      {words ? t("grade.words", { count: words }) : ""}
                    </span>
                  </div>
                  {current.isLate ? <Pill tone="bad">{t("grade.late")}</Pill> : <Pill tone="ok">{t("grade.onTime")}</Pill>}
                </div>
                {current.bodyText ? (
                  <div className={cx("prose", isLatin(current.bodyText) && "lat ltr")} style={{ textAlign: isLatin(current.bodyText) ? "left" : "start", fontSize: 16, lineHeight: 1.9, maxWidth: "none", whiteSpace: "pre-wrap" }}>
                    {current.bodyText}
                  </div>
                ) : null}
                {current.linkUrl ? (
                  <a className="flex items-center gap-2 well" href={current.linkUrl} target="_blank" rel="noopener noreferrer">
                    <Icon name="link" size="s" />
                    <span className="sm min-w-0 flex-1 ltr" style={{ overflow: "hidden", textOverflow: "ellipsis" }}>
                      {current.linkUrl}
                    </span>
                    <Icon name="ext" size="s" />
                  </a>
                ) : null}
                {current.filePath ? (
                  <a className="flex items-center gap-2 well" href={current.filePath} target="_blank" rel="noopener noreferrer">
                    <Icon name="clip" size="s" />
                    <span className="sm min-w-0 flex-1 ltr">{current.originalFileName || t("grade.file")}</span>
                    <Icon name="download" size="s" />
                  </a>
                ) : null}
                {!current.bodyText && !current.linkUrl && !current.filePath ? <p className="sm mut">{t("grade.emptySubmission")}</p> : null}
              </article>
            ) : null}

            {current && draft ? (
              <aside data-sticky-aside className="card flex flex-col gap-4 sm:sticky sm:top-24">
                <div className="flex items-center gap-3 justify-between">
                  <b className="h3">{draft.rubric ? t("grade.rubric") : t("grade.score")}</b>
                  <b className="h2 tabular-nums">
                    {num(total)} <small className="sm mut">{t("grade.outOf", { max })}</small>
                  </b>
                </div>
                <div className="flex items-center gap-3 justify-between sm">
                  <span>{t("grade.useRubric")}</span>
                  <Switch on={draft.rubric} onChange={(v) => setDraft({ ...draft, rubric: v })} label={t("grade.rubric")} />
                </div>
                {draft.rubric ? (
                  CRITERIA.map(([k, label]) => (
                    <div key={k} className="flex flex-col gap-1">
                      <div className="flex items-center gap-3 justify-between sm">
                        <b>{t(label)}</b>
                        <span className="tabular-nums mut">
                          {t("grade.scoreOf", { score: draft[k], max })}
                        </span>
                      </div>
                      <div className="seg" style={{ width: "100%" }} role="radiogroup" aria-label={t(label)}>
                        {[1, 2, 3, 4, 5].map((n) => {
                          const val = Math.round((max * n) / 5);
                          return (
                            <button key={n} type="button" role="radio" aria-checked={draft[k] === val} className={cx("min-w-0 flex-1", draft[k] === val && "on")} style={{ justifyContent: "center" }} onClick={() => setDraft({ ...draft, [k]: val })}>
                              {num(val)}
                            </button>
                          );
                        })}
                      </div>
                    </div>
                  ))
                ) : (
                  <Field label={t("grade.score")}>
                    <input className="inp tabular-nums" type="number" min={0} max={max} value={draft.score} onChange={(e) => setDraft({ ...draft, score: Math.max(0, Math.min(max, Number(e.target.value) || 0)) })} />
                  </Field>
                )}
                {draft.rubric ? <span className="xs mut">{t("grade.rubricNote")}</span> : null}
                <Field label={t("grade.feedback")}>
                  <textarea className="inp" rows={4} value={draft.feedback} onChange={(e) => setDraft({ ...draft, feedback: e.target.value })} maxLength={4000} placeholder={t("grade.feedbackPh")} />
                </Field>
                <div className="flex items-center gap-2">
                  <button type="button" className="btn sec min-w-0 flex-1" disabled={busy} onClick={() => void grade(false)}>
                    {t("common.save")}
                  </button>
                  <button type="button" className="btn pri min-w-0 flex-1" disabled={busy} onClick={() => void grade(true)}>
                    {t("grade.saveNext")}
                    <Icon name="arrowL" size="s" />
                  </button>
                </div>
              </aside>
            ) : null}
          </div>
        </>
      )}
    </DashShell>
  );
}
