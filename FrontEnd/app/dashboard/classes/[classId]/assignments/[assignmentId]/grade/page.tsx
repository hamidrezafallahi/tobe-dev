"use client";

import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";

import DashShell from "@components/shell/DashShell";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, PageHead, Pill, Switch, cx } from "@components/ui/kit";
import { fa, fullDateFa, timeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { isSubmittedStatus, isTextSubmissionType, type AssignmentSubmissionItem, type ClassAssignmentItem } from "@models/index";
import { useAppSelector } from "@store/index";

type ClassInfo = { id: number; title: string };
type Draft = { content: number; organization: number; language: number; score: number; feedback: string; rubric: boolean };
const CRITERIA: Array<[keyof Pick<Draft, "content" | "organization" | "language">, string]> = [
  ["content", "محتوا"],
  ["organization", "سازمان‌دهی"],
  ["language", "زبان"],
];
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const waiting = (r: AssignmentSubmissionItem) => r.score == null && (isSubmittedStatus(r.status) || r.status === "Resubmitted" || r.status === 3);

/** Teacher: grade hand-ins one by one — list · submission · rubric/feedback with "save & next". */
export default function AssignmentGradePage() {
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
    const r = await run(`Assignments/${assignmentId}/submissions/${current.id}/grade`, "POST", body, "نمره ثبت شد");
    if (!r.ok) return;
    await queue.refetch();
    if (next) {
      const after = rows.filter((x) => x.id !== current.id && waiting(x));
      setCurrentId(after[0]?.id ?? current.id);
    }
  }


  return (
    <DashShell title="تصحیح" back={`/dashboard/classes/${classId}/assignments`}>
      <PageHead
        title={assignment?.title ?? "تصحیح تکلیف"}
        latin={assignment ? isLatin(assignment.title) : false}
        sub={`${cls?.title ?? ""}${cls ? " · " : ""}${fa(rows.length)} تحویل${assignment?.studentCount ? ` از ${fa(assignment.studentCount)}` : ""} · ${fa(pending)} منتظر تصحیح · نمرهٔ کل ${fa(max)}`}
        crumbs={[[cls?.title ?? "کلاس", `/dashboard/classes/${classId}/modules`], ["تکالیف", `/dashboard/classes/${classId}/assignments`], ["تصحیح"]]}
      />
      {!canGrade ? (
        <Empty icon="lock" title="فقط استاد و پذیرش می‌توانند تصحیح کنند" />
      ) : queue.isLoading ? (
        <LoadingCards n={2} h={220} />
      ) : queue.error ? (
        <ErrorNote onRetry={() => void queue.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="inbox" title="هنوز تحویلی نرسیده است" text="بعد از ارسال زبان‌آموزان، تحویل‌ها اینجا صف می‌شوند." />
      ) : (
        <>
          <div className="t-only" style={{ maxWidth: 420 }}>
            <Field label="زبان‌آموز">
              <select className="inp" value={current?.id ?? ""} onChange={(e) => setCurrentId(Number(e.target.value))}>
                {rows.map((r) => (
                  <option key={r.id} value={r.id}>
                    {r.studentName} · {r.score != null ? `${fa(r.score)}` : waiting(r) ? "منتظر" : "—"}
                  </option>
                ))}
              </select>
            </Field>
          </div>
          <div className="gradegrid">
            <aside className="card s col gap-xs d-only">
              <b className="sm" style={{ padding: "4px 6px 8px" }}>
                تحویل‌ها
              </b>
              {rows.map((r) => (
                <button key={r.id} type="button" className="row gap-s" onClick={() => setCurrentId(r.id)} style={{ padding: 8, borderRadius: 10, background: current?.id === r.id ? "var(--teal-1)" : undefined, textAlign: "start" }} aria-current={current?.id === r.id ? "true" : undefined}>
                  <Av name={r.studentName ?? "?"} size="s" />
                  <span className="sm m6 grow" style={{ minWidth: 0, overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                    {r.studentName}
                  </span>
                  {r.score != null ? <Pill tone="ok">{fa(r.score)}</Pill> : r.isLate ? <Pill tone="bad">با تأخیر</Pill> : <Pill tone="warn">منتظر</Pill>}
                </button>
              ))}
              {assignment?.studentCount && assignment.studentCount > rows.length ? (
                <span className="xs mut" style={{ padding: "8px 6px 0" }}>
                  {fa(assignment.studentCount - rows.length)} نفر هنوز تحویل نداده‌اند.
                </span>
              ) : null}
            </aside>

            {current ? (
              <article className="card col gap-m" style={{ minWidth: 0 }}>
                <div className="row gap-s">
                  <Av name={current.studentName ?? "?"} />
                  <div className="col grow" style={{ gap: 0 }}>
                    <b>{current.studentName}</b>
                    <span className="xs mut">
                      {current.submittedAt ? `ارسال: ${fullDateFa(current.submittedAt)} ${timeFa(current.submittedAt)}` : ""}
                      {words ? ` · ${fa(words)} کلمه` : ""}
                    </span>
                  </div>
                  {current.isLate ? <Pill tone="bad">با تأخیر</Pill> : <Pill tone="ok">به‌موقع</Pill>}
                </div>
                {current.bodyText ? (
                  <div className={cx("prose", isLatin(current.bodyText) && "lat ltr")} style={{ textAlign: isLatin(current.bodyText) ? "left" : "start", fontSize: 16, lineHeight: 1.9, maxWidth: "none", whiteSpace: "pre-wrap" }}>
                    {current.bodyText}
                  </div>
                ) : null}
                {current.linkUrl ? (
                  <a className="row gap-s well" href={current.linkUrl} target="_blank" rel="noopener noreferrer">
                    <Icon name="link" size="s" />
                    <span className="sm grow ltr" style={{ overflow: "hidden", textOverflow: "ellipsis" }}>
                      {current.linkUrl}
                    </span>
                    <Icon name="ext" size="s" />
                  </a>
                ) : null}
                {current.filePath ? (
                  <a className="row gap-s well" href={current.filePath} target="_blank" rel="noopener noreferrer">
                    <Icon name="clip" size="s" />
                    <span className="sm grow ltr">{current.originalFileName || "فایل تحویل"}</span>
                    <Icon name="download" size="s" />
                  </a>
                ) : null}
                {!current.bodyText && !current.linkUrl && !current.filePath ? <p className="sm mut">تحویل خالی است.</p> : null}
              </article>
            ) : null}

            {current && draft ? (
              <aside className="card col gap-m sticky">
                <div className="row between">
                  <b className="h3">{draft.rubric ? "روبریک نگارش" : "نمره"}</b>
                  <b className="h2 num">
                    {fa(total)} <small className="sm mut">از {fa(max)}</small>
                  </b>
                </div>
                <div className="row between sm">
                  <span>استفاده از روبریک (محتوا، سازمان‌دهی، زبان)</span>
                  <Switch on={draft.rubric} onChange={(v) => setDraft({ ...draft, rubric: v })} label="روبریک نگارش" />
                </div>
                {draft.rubric ? (
                  CRITERIA.map(([k, t]) => (
                    <div key={k} className="col gap-xs">
                      <div className="row between sm">
                        <b>{t}</b>
                        <span className="num mut">
                          {fa(draft[k])} از {fa(max)}
                        </span>
                      </div>
                      <div className="seg" style={{ width: "100%" }} role="radiogroup" aria-label={t}>
                        {[1, 2, 3, 4, 5].map((n) => {
                          const val = Math.round((max * n) / 5);
                          return (
                            <button key={n} type="button" role="radio" aria-checked={draft[k] === val} className={cx("grow", draft[k] === val && "on")} style={{ justifyContent: "center" }} onClick={() => setDraft({ ...draft, [k]: val })}>
                              {fa(val)}
                            </button>
                          );
                        })}
                      </div>
                    </div>
                  ))
                ) : (
                  <Field label="نمره">
                    <input className="inp num" type="number" min={0} max={max} value={draft.score} onChange={(e) => setDraft({ ...draft, score: Math.max(0, Math.min(max, Number(e.target.value) || 0)) })} />
                  </Field>
                )}
                {draft.rubric ? <span className="xs mut">نمرهٔ نهایی میانگین سه معیار است.</span> : null}
                <Field label="بازخورد">
                  <textarea className="inp" rows={4} value={draft.feedback} onChange={(e) => setDraft({ ...draft, feedback: e.target.value })} maxLength={4000} placeholder="نکتهٔ مثبت + یک مورد برای بهتر شدن" />
                </Field>
                <div className="row gap-s">
                  <button type="button" className="btn sec grow" disabled={busy} onClick={() => void grade(false)}>
                    ذخیره
                  </button>
                  <button type="button" className="btn pri grow" disabled={busy} onClick={() => void grade(true)}>
                    ثبت و بعدی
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
