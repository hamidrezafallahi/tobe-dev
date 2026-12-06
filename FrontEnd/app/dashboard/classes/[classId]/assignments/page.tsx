"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useState, type FormEvent } from "react";

import SubmissionDrawer, { type SubmissionTarget } from "@components/learn/SubmissionDrawer";
import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Bar, Empty, ErrorNote, Field, Icon, LoadingCards, Pill, Seg, Switch, cx } from "@components/ui/kit";
import { Drawer } from "@components/ui/overlay";
import { DateTimeField } from "@components/ui/DateTime";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { isDraftStatus, submissionStatusKey, submissionTypeKey, type ClassAssignmentItem, type HomeworkInbox } from "@models/index";
import { useAppSelector } from "@store/index";

type Form = { id?: number; title: string; instructions: string; dueAt: string; maxScore: string; submissionType: string; allowLate: boolean };
const isLatin = (s: string) => /[A-Za-z]/.test(s) && !/[؀-ۿ]/.test(s);
const TYPE_NUM: Record<string, number> = { File: 0, Text: 1, Link: 2, Mixed: 3 };

function localInput(iso?: string) {
  const d = iso ? new Date(iso) : new Date(Date.now() + 7 * 86_400_000);
  if (!iso) d.setHours(23, 59, 0, 0);
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}
const blank = (): Form => ({ title: "", instructions: "", dueAt: localInput(), maxScore: "20", submissionType: "3", allowLate: true });

export default function ClassAssignmentsPage() {
  const { t, num, fmtDayDate, fmtTime, timeLeft } = useI18n();
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const canManage = hasStaffAccess(role) || role === "Teacher";
  const isStudent = role === "Student";
  const list = useApi<ClassAssignmentItem[]>(classId ? `Assignments?classId=${classId}` : null, { id: `assignments-${classId}` });
  const inbox = useApi<HomeworkInbox>(isStudent ? "Assignments/inbox" : null, { id: "shell-inbox" });
  const { run, busy } = useAction();
  const [form, setForm] = useState<Form | null>(null);
  const [target, setTarget] = useState<SubmissionTarget | null>(null);
  const rows = list.data ?? [];
  const mine = new Map([...(inbox.data?.open ?? []), ...(inbox.data?.past ?? [])].map((h) => [h.id, h]));

  async function save(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    const score = Number(form.maxScore);
    if (!form.title.trim() || !Number.isFinite(score) || score <= 0) return;
    const body = {
      classId,
      title: form.title.trim(),
      instructions: form.instructions.trim() || null,
      dueAtUtc: new Date(form.dueAt).toISOString(),
      maxScore: score,
      submissionType: Number(form.submissionType),
      allowLate: form.allowLate,
      moduleId: null,
    };
    const r = form.id ? await run(`Assignments/${form.id}`, "PUT", body, t("hw.updated")) : await run("Assignments", "POST", body, t("hw.published"));
    if (r.ok) {
      setForm(null);
      void list.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm(t("hw.confirmDelete"))) return;
    const r = await run(`Assignments/${form.id}`, "DELETE", undefined, t("hw.deleted"));
    if (r.ok) {
      setForm(null);
      void list.refetch();
    }
  }
  const edit = (a: ClassAssignmentItem) =>
    setForm({
      id: a.id,
      title: a.title,
      instructions: a.instructions ?? "",
      dueAt: localInput(a.dueAtUtc),
      maxScore: String(a.maxScore),
      submissionType: String(typeof a.submissionType === "number" ? a.submissionType : TYPE_NUM[a.submissionType] ?? 3),
      allowLate: a.allowLate,
    });

  return (
    <DashShell title={t("hw.title")} back={isStudent ? `/dashboard/classes/${classId}/learn` : "/dashboard"}>
      <ClassHead classId={classId} active="assignments" />
      <div className="flex items-center justify-between flex-wrap gap-2">
        <h2 className="h2">{t("hw.title")}</h2>
        {canManage ? (
          <button type="button" className="btn pri" onClick={() => setForm(blank())}>
            <Icon name="plus" size="s" />
            {t("hw.new")}
          </button>
        ) : null}
      </div>
      {list.isLoading ? (
        <LoadingCards n={3} h={80} />
      ) : list.error ? (
        <ErrorNote text={list.error} onRetry={() => void list.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="inbox" title={t("hw.emptyT")} action={canManage ? <button type="button" className="btn pri" onClick={() => setForm(blank())}>{t("hw.new")}</button> : undefined} />
      ) : canManage ? (
        <DataTable
          rows={rows}
          rowKey={(a) => a.id}
          columns={[
            {
              header: t("hw.colTitle"),
              cell: (a) => (
                <span className="flex flex-col gap-3" style={{ gap: 0 }}>
                  <b className={cx(isLatin(a.title) && "lat ltr")} style={{ textAlign: "start" }}>
                    {a.title}
                  </b>
                  <span className="xs mut">{t(submissionTypeKey(a.submissionType))}</span>
                </span>
              ),
            },
            { header: t("hw.colDue"), cell: (a) => <span className="sm">{fmtDayDate(a.dueAtUtc)} · {fmtTime(a.dueAtUtc)}</span> },
            { header: t("hw.colMax"), cell: (a) => <span className="tabular-nums">{num(a.maxScore)}</span> },
            {
              header: t("hw.colSubmitted"),
              cell: (a) => {
                const total = a.studentCount ?? 0;
                const done = a.submittedCount ?? 0;
                return total ? (
                  <span className="flex items-center gap-2" style={{ minWidth: 120 }}>
                    <Bar value={(done / total) * 100} small />
                    <span className="xs tabular-nums">
                      {num(done)}/{num(total)}
                    </span>
                  </span>
                ) : (
                  <span className="xs mut">—</span>
                );
              },
            },
            { header: t("hw.colUngraded"), cell: (a) => <Pill tone={a.ungradedCount ? "warn" : ""}>{num(a.ungradedCount ?? 0)}</Pill> },
            {
              header: t("hw.colStatus"),
              cell: (a) => (new Date(a.dueAtUtc).getTime() > Date.now() ? <Pill tone="ok">{t("hw.open")}</Pill> : a.allowLate ? <Pill tone="warn">{t("hw.pastLate")}</Pill> : <Pill tone="out">{t("hw.closed")}</Pill>),
            },
            {
              header: "",
              end: true,
              cell: (a) => (
                <span className="flex items-center gap-1" style={{ justifyContent: "flex-end" }}>
                  <Link className={cx("btn xs", a.ungradedCount ? "pri" : "sec")} href={`/dashboard/classes/${classId}/assignments/${a.id}/grade`}>
                    {a.ungradedCount ? t("hw.grade") : t("hw.submissions")}
                  </Link>
                  <button type="button" className="btn ghost xs" onClick={() => edit(a)}>
                    {t("hw.edit")}
                  </button>
                </span>
              ),
            },
          ]}
        />
      ) : (
        <div className="flex flex-col gap-2">
          <ResponsiveList>{rows.map((a) => {
            const h = mine.get(a.id);
            const open = new Date(a.dueAtUtc).getTime() > Date.now();
            return (
              <div key={a.id} className="card s flex items-center gap-4 flex-wrap">
                <span className={cx("ico", h?.score != null ? "ok" : !open ? "navy" : new Date(a.dueAtUtc).getTime() - Date.now() < 86_400_000 && "warn")}>
                  <Icon name={h?.score != null ? "checkC" : "inbox"} />
                </span>
                <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 2, minWidth: 220 }}>
                  <b className={cx(isLatin(a.title) && "lat ltr")} style={{ textAlign: "start" }}>
                    {a.title}
                  </b>
                  <span className="xs mut">
                    {t("hw.meta", { due: fmtDayDate(a.dueAtUtc), max: a.maxScore, type: t(submissionTypeKey(a.submissionType)) })}
                    {a.allowLate ? t("hw.lateOk") : ""}
                  </span>
                </div>
                <div className="flex items-center gap-2 flex-wrap">
                  {open ? <Pill tone="teal">{timeLeft(a.dueAtUtc)}</Pill> : null}
                  {h?.score != null ? (
                    <Pill tone="ok">
                      {t("hw.scoreOf", { score: h.score, max: a.maxScore })}
                    </Pill>
                  ) : h?.submissionStatus != null ? (
                    <Pill tone={isDraftStatus(h.submissionStatus) ? "navy" : "teal"}>{t(submissionStatusKey(h.submissionStatus))}</Pill>
                  ) : (
                    <Pill>{open ? t("hw.notSubmitted") : t("hw.missed")}</Pill>
                  )}
                  <button type="button" className={cx("btn sm", open ? "pri" : "sec")} onClick={() => setTarget({ ...a, classTitle: null, instructions: a.instructions ?? null })}>
                    {open ? t("hw.viewSubmit") : t("hw.viewSubmission")}
                  </button>
                </div>
              </div>
            );
          })}</ResponsiveList>
        </div>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? t("hw.editTitle") : t("hw.new")}
        footer={
          <>
            {form?.id ? (
              <button type="button" className="btn bad-o" onClick={() => void remove()} disabled={busy}>
                {t("common.delete")}
              </button>
            ) : null}
            <button type="submit" form="assignment-form" className="btn pri min-w-0 flex-1" disabled={busy || !form?.title.trim()}>
              {form?.id ? t("common.save") : t("hw.publish")}
            </button>
          </>
        }
      >
        {form ? (
          <form id="assignment-form" className="flex flex-col gap-4" onSubmit={(e) => void save(e)}>
            <Field label={t("hw.titleLabel")}>
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={200} placeholder="Writing · Plan your dream trip" required />
            </Field>
            <Field label={t("hw.instructions")} optional>
              <textarea className="inp" rows={4} value={form.instructions} onChange={(e) => setForm({ ...form, instructions: e.target.value })} maxLength={4000} />
            </Field>
            <div className="fgrid">
              <Field label={t("hw.due")}>
                <DateTimeField value={form.dueAt} onChange={(v) => setForm({ ...form, dueAt: v })} required />
              </Field>
              <Field label={t("hw.max")}>
                <input className="inp tabular-nums" type="number" min={1} max={1000} value={form.maxScore} onChange={(e) => setForm({ ...form, maxScore: e.target.value })} required />
              </Field>
            </div>
            <div className="flex flex-col gap-2">
              <span className="lbl">{t("hw.type")}</span>
              <Seg<string>
                items={[
                  { value: "0", label: t("models.submissionType.File") },
                  { value: "1", label: t("models.submissionType.Text") },
                  { value: "2", label: t("models.submissionType.Link") },
                  { value: "3", label: t("models.submissionType.Mixed") },
                ]}
                value={form.submissionType}
                onChange={(v) => setForm({ ...form, submissionType: v })}
                label={t("hw.type")}
                stretch
              />
            </div>
            <div className="flex items-center gap-3 justify-between sm m6">
              <span>{t("hw.allowLate")}</span>
              <Switch on={form.allowLate} onChange={(v) => setForm({ ...form, allowLate: v })} label={t("hw.allowLateSwitch")} />
            </div>
            <p className="xs mut">{t("hw.rubricNote")}</p>
          </form>
        ) : null}
      </Drawer>

      <SubmissionDrawer target={target} onClose={() => setTarget(null)} onChanged={() => void inbox.refetch()} />
    </DashShell>
  );
}

