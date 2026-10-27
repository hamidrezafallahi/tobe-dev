"use client";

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
import { dayDateFa, fa, leftFa, timeFa } from "@lib/fa";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import { isDraftStatus, submissionStatusLabel, submissionTypeLabel, type ClassAssignmentItem, type HomeworkInbox } from "@models/index";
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
    const r = form.id ? await run(`Assignments/${form.id}`, "PUT", body, "تکلیف به‌روز شد") : await run("Assignments", "POST", body, "تکلیف منتشر شد");
    if (r.ok) {
      setForm(null);
      void list.refetch();
    }
  }
  async function remove() {
    if (!form?.id || !window.confirm("این تکلیف و تحویل‌هایش حذف شود؟")) return;
    const r = await run(`Assignments/${form.id}`, "DELETE", undefined, "تکلیف حذف شد");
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
    <DashShell title="تکالیف" back={isStudent ? `/dashboard/classes/${classId}/learn` : "/dashboard"}>
      <ClassHead classId={classId} active="assignments" />
      <div className="row between wrap-r gap-s">
        <h2 className="h2">تکالیف</h2>
        {canManage ? (
          <button type="button" className="btn pri" onClick={() => setForm(blank())}>
            <Icon name="plus" size="s" />
            تکلیف تازه
          </button>
        ) : null}
      </div>
      {list.isLoading ? (
        <LoadingCards n={3} h={80} />
      ) : list.error ? (
        <ErrorNote onRetry={() => void list.refetch()} />
      ) : rows.length === 0 ? (
        <Empty icon="inbox" title="هنوز تکلیفی ثبت نشده است" action={canManage ? <button type="button" className="btn pri" onClick={() => setForm(blank())}>تکلیف تازه</button> : undefined} />
      ) : canManage ? (
        <DataTable
          rows={rows}
          rowKey={(a) => a.id}
          columns={[
            {
              header: "عنوان",
              cell: (a) => (
                <span className="col" style={{ gap: 0 }}>
                  <b className={cx(isLatin(a.title) && "lat ltr")} style={{ textAlign: "start" }}>
                    {a.title}
                  </b>
                  <span className="xs mut">{submissionTypeLabel(a.submissionType)}</span>
                </span>
              ),
            },
            { header: "مهلت", cell: (a) => <span className="sm">{dayDateFa(a.dueAtUtc)} · {timeFa(a.dueAtUtc)}</span> },
            { header: "نمرهٔ کل", cell: (a) => <span className="num">{fa(a.maxScore)}</span> },
            {
              header: "تحویل‌شده",
              cell: (a) => {
                const total = a.studentCount ?? 0;
                const done = a.submittedCount ?? 0;
                return total ? (
                  <span className="row gap-s" style={{ minWidth: 120 }}>
                    <Bar value={(done / total) * 100} small />
                    <span className="xs num">
                      {fa(done)}/{fa(total)}
                    </span>
                  </span>
                ) : (
                  <span className="xs mut">—</span>
                );
              },
            },
            { header: "منتظر تصحیح", cell: (a) => <Pill tone={a.ungradedCount ? "warn" : ""}>{fa(a.ungradedCount ?? 0)}</Pill> },
            {
              header: "وضعیت",
              cell: (a) => (new Date(a.dueAtUtc).getTime() > Date.now() ? <Pill tone="ok">باز</Pill> : a.allowLate ? <Pill tone="warn">مهلت گذشته · تأخیر مجاز</Pill> : <Pill tone="out">بسته</Pill>),
            },
            {
              header: "",
              end: true,
              cell: (a) => (
                <span className="row gap-xs" style={{ justifyContent: "flex-end" }}>
                  <Link className={cx("btn xs", a.ungradedCount ? "pri" : "sec")} href={`/dashboard/classes/${classId}/assignments/${a.id}/grade`}>
                    {a.ungradedCount ? "تصحیح" : "تحویل‌ها"}
                  </Link>
                  <button type="button" className="btn ghost xs" onClick={() => edit(a)}>
                    ویرایش
                  </button>
                </span>
              ),
            },
          ]}
        />
      ) : (
        <div className="col gap-s">
          {rows.map((a) => {
            const h = mine.get(a.id);
            const open = new Date(a.dueAtUtc).getTime() > Date.now();
            return (
              <div key={a.id} className="card s row gap-m wrap-r">
                <span className={cx("ico", h?.score != null ? "ok" : !open ? "navy" : new Date(a.dueAtUtc).getTime() - Date.now() < 86_400_000 && "warn")}>
                  <Icon name={h?.score != null ? "checkC" : "inbox"} />
                </span>
                <div className="col grow" style={{ gap: 2, minWidth: 220 }}>
                  <b className={cx(isLatin(a.title) && "lat ltr")} style={{ textAlign: "start" }}>
                    {a.title}
                  </b>
                  <span className="xs mut">
                    مهلت {dayDateFa(a.dueAtUtc)} · نمرهٔ کل {fa(a.maxScore)} · {submissionTypeLabel(a.submissionType)}
                    {a.allowLate ? " · تأخیر مجاز" : ""}
                  </span>
                </div>
                <div className="row gap-s wrap-r">
                  {open ? <Pill tone="teal">{leftFa(a.dueAtUtc)}</Pill> : null}
                  {h?.score != null ? (
                    <Pill tone="ok">
                      نمره: {fa(h.score)} از {fa(a.maxScore)}
                    </Pill>
                  ) : h?.submissionStatus != null ? (
                    <Pill tone={isDraftStatus(h.submissionStatus) ? "navy" : "teal"}>{submissionStatusLabel(h.submissionStatus)}</Pill>
                  ) : (
                    <Pill>{open ? "تحویل نشده" : "تحویل نشد"}</Pill>
                  )}
                  <button type="button" className={cx("btn sm", open ? "pri" : "sec")} onClick={() => setTarget({ ...a, classTitle: null, instructions: a.instructions ?? null })}>
                    {open ? "مشاهده و تحویل" : "دیدن تحویل"}
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      )}

      <Drawer
        open={form !== null}
        onClose={() => setForm(null)}
        title={form?.id ? "ویرایش تکلیف" : "تکلیف تازه"}
        footer={
          <>
            {form?.id ? (
              <button type="button" className="btn bad-o" onClick={() => void remove()} disabled={busy}>
                حذف
              </button>
            ) : null}
            <button type="submit" form="assignment-form" className="btn pri grow" disabled={busy || !form?.title.trim()}>
              {form?.id ? "ذخیره" : "انتشار"}
            </button>
          </>
        }
      >
        {form ? (
          <form id="assignment-form" className="col gap-m" onSubmit={(e) => void save(e)}>
            <Field label="عنوان">
              <input className="inp" value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} maxLength={200} placeholder="Writing · Plan your dream trip" required />
            </Field>
            <Field label="دستور کار" optional>
              <textarea className="inp" rows={4} value={form.instructions} onChange={(e) => setForm({ ...form, instructions: e.target.value })} maxLength={4000} />
            </Field>
            <div className="fgrid">
              <Field label="مهلت">
                <DateTimeField value={form.dueAt} onChange={(v) => setForm({ ...form, dueAt: v })} required />
              </Field>
              <Field label="نمرهٔ کل">
                <input className="inp num" type="number" min={1} max={1000} value={form.maxScore} onChange={(e) => setForm({ ...form, maxScore: e.target.value })} required />
              </Field>
            </div>
            <div className="col gap-s">
              <span className="lbl">نوع تحویل</span>
              <Seg<string>
                items={[
                  { value: "0", label: "فایل" },
                  { value: "1", label: "متن" },
                  { value: "2", label: "لینک" },
                  { value: "3", label: "ترکیبی" },
                ]}
                value={form.submissionType}
                onChange={(v) => setForm({ ...form, submissionType: v })}
                label="نوع تحویل"
                stretch
              />
            </div>
            <div className="row between sm m6">
              <span>تحویل با تأخیر مجاز است</span>
              <Switch on={form.allowLate} onChange={(v) => setForm({ ...form, allowLate: v })} label="تحویل با تأخیر" />
            </div>
            <p className="xs mut">برای تکالیف نوشتاری، هنگام تصحیح روبریک (محتوا، سازمان‌دهی، زبان) در دسترس است.</p>
          </form>
        ) : null}
      </Drawer>

      <SubmissionDrawer target={target} onClose={() => setTarget(null)} onChanged={() => void inbox.refetch()} />
    </DashShell>
  );
}

