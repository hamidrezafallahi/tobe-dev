"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState, type FormEvent } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, Pill } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { fa, pct } from "@lib/fa";
import { downloadApiFile } from "@lib/download";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { ClassGradebook, CompletionEligibilityItem, GradebookRow } from "@models/index";
import { useAppSelector } from "@store/index";

const SOURCE_FA: Record<string, string> = { Class: "وزن این کلاس", Course: "وزن دوره", Default: "وزن پیش‌فرض مؤسسه" };
const p = (v?: number | null) => (v == null ? "—" : pct(Math.round(v)));

export default function ClassGradebookPage() {
  const params = useParams<{ classId: string }>();
  const classId = Number(params?.classId ?? 0);
  const role = useAppSelector((s) => s.auth.role);
  const toast = useToast();
  const canView = hasStaffAccess(role) || role === "Teacher";
  const staff = hasStaffAccess(role);
  const book = useApi<ClassGradebook>(classId && canView ? `Gradebook?classId=${classId}` : null, { id: `gradebook-${classId}` });
  const elig = useApi<CompletionEligibilityItem[]>(classId && staff ? `Certificates/completion-eligibility?classId=${classId}` : null, { id: `completion-elig-${classId}` });
  const { run, busy } = useAction();
  const [weights, setWeights] = useState<{ a: string; h: string; q: string } | null>(null);
  const [downloading, setDownloading] = useState<string | null>(null);

  const w = book.data?.weights;
  const rows = [...(book.data?.rows ?? [])].sort((x, y) => y.finalPercent - x.finalPercent);
  const eligBy = new Map((elig.data ?? []).map((e) => [e.studentUserId, e]));
  const reqAtt = elig.data?.[0]?.requiredAttendancePercent ?? 80;
  const reqFinal = elig.data?.[0]?.requiredFinalPercent ?? 70;
  const sum = weights ? Number(weights.a) + Number(weights.h) + Number(weights.q) : 100;

  async function saveWeights(e: FormEvent) {
    e.preventDefault();
    if (!weights || sum !== 100) return;
    const r = await run("Gradebook/weights", "PUT", { classId, attendancePercent: Number(weights.a), homeworkPercent: Number(weights.h), quizzesPercent: Number(weights.q) }, "وزن‌ها ذخیره شد");
    if (r.ok) {
      setWeights(null);
      void book.refetch();
    }
  }
  async function download(path: string, name: string, key: string) {
    setDownloading(key);
    const ok = await downloadApiFile(path, name);
    setDownloading(null);
    if (!ok) toast("دانلود ممکن نشد.", true);
  }
  async function issue(enrollmentId: number) {
    const r = await run<{ serialNumber?: string }>("Certificates/completion", "POST", { enrollmentId });
    if (r.ok) {
      toast(r.data?.serialNumber ? `گواهی صادر شد: ${r.data.serialNumber}` : "گواهی صادر شد");
      void elig.refetch();
    }
  }

  const certCell = (r: GradebookRow) => {
    const e = eligBy.get(r.studentUserId);
    if (e?.certificateId)
      return (
        <button type="button" className="btn ghost xs" disabled={downloading === `c${e.certificateId}`} onClick={() => void download(`Certificates/${e.certificateId}/certificate.pdf`, `certificate-${e.serialNumber ?? e.certificateId}.pdf`, `c${e.certificateId}`)}>
          <Icon name="award" size="s" />
          <span className="num ltr">{e.serialNumber ?? "PDF"}</span>
        </button>
      );
    if (e?.eligible)
      return staff ? (
        <button type="button" className="btn soft xs" disabled={busy} onClick={() => void issue(e.enrollmentId)}>
          صدور گواهی
        </button>
      ) : (
        <Pill tone="ok">واجد شرایط</Pill>
      );
    // Only a Completed enrollment can be certified; point staff to where that happens.
    if (staff && e && !e.enrollmentCompleted && e.attendanceMet && e.finalGradeMet)
      return (
        <Link className="lnk sm" href={`/dashboard/classes/${classId}/enrollments`} title="گواهی پایان دوره بعد از «تکمیل دوره» در ثبت‌نام‌ها صادر می‌شود">
          تکمیل دوره برای صدور
        </Link>
      );
    const attOk = (r.attendancePercent ?? 0) >= reqAtt;
    const finOk = r.finalPercent >= reqFinal;
    if (attOk && finOk) return <Pill tone="ok">واجد شرایط</Pill>;
    return <Pill tone="bad">{!finOk ? "در خطر" : "حضور کم"}</Pill>;
  };

  return (
    <DashShell title="دفتر نمره" back="/dashboard">
      <ClassHead classId={classId} active="gradebook" />
      {!canView ? (
        <Empty icon="lock" title="دفتر نمره برای استاد و پذیرش است" />
      ) : book.isLoading ? (
        <LoadingCards n={2} />
      ) : book.error ? (
        <ErrorNote onRetry={() => void book.refetch()} />
      ) : (
        <>
          <div className="row between wrap-r gap-m">
            <div className="row wrap-r gap-s">
              {(
                [
                  ["حضور", w?.attendancePercent],
                  ["تکالیف", w?.homeworkPercent],
                  ["آزمون‌ها", w?.quizzesPercent],
                ] as Array<[string, number | undefined]>
              ).map(([t, v]) => (
                <span key={t} className="pill navy" style={{ height: 30, fontSize: 13 }}>
                  {t} <b>{p(v)}</b>
                </span>
              ))}
              <span className="xs mut">{SOURCE_FA[w?.source ?? "Default"] ?? ""}</span>
              <button type="button" className="lnk sm" onClick={() => setWeights({ a: String(w?.attendancePercent ?? 20), h: String(w?.homeworkPercent ?? 40), q: String(w?.quizzesPercent ?? 40) })}>
                ویرایش وزن‌ها
              </button>
            </div>
            {staff ? (
              <button type="button" className="btn sec sm" disabled={downloading === "csv"} onClick={() => void download(`Gradebook/report.csv?classId=${classId}`, `gradebook-class-${classId}.csv`, "csv")}>
                <Icon name="download" size="s" />
                خروجی CSV
              </button>
            ) : null}
          </div>
          <DataTable
            rows={rows}
            rowKey={(r) => r.studentUserId}
            empty={<Empty icon="users" title="هنوز زبان‌آموزی در این کلاس نیست" />}
            columns={[
              {
                header: "زبان‌آموز",
                cell: (r) => (
                  <span className="row gap-s">
                    <Av name={r.studentName} size="s" />
                    <b className="sm">{r.studentName}</b>
                    {r.enrollmentStatus === "Completed" ? <Pill tone="navy">تکمیل‌شده</Pill> : null}
                  </span>
                ),
              },
              { header: "حضور", end: true, cell: (r) => <span className="num" title={`${fa(r.presentOrExcusedCount)} از ${fa(r.occurrenceCount)} جلسه`}>{p(r.attendancePercent)}</span> },
              { header: "تکالیف", end: true, cell: (r) => <span className="num" title={`${fa(r.gradedAssignmentCount)} از ${fa(r.assignmentCount)} تکلیف`}>{p(r.homeworkPercent)}</span> },
              { header: "آزمون‌ها", end: true, cell: (r) => <span className="num" title={`${fa(r.completedQuizCount)} از ${fa(r.quizCount)} آزمون`}>{p(r.quizPercent)}</span> },
              { header: "نمرهٔ نهایی", end: true, cell: (r) => <b className="num" style={{ color: r.finalPercent < reqFinal ? "var(--bad)" : "var(--ink)" }}>{p(r.finalPercent)}</b> },
              { header: "گواهی", cell: certCell },
            ]}
          />
          <p className="xs mut">
            حد نصاب گواهی پایان دوره: حضور {pct(reqAtt)} و نمرهٔ نهایی {pct(reqFinal)} (از تنظیمات مؤسسه).
          </p>
        </>
      )}

      <Modal
        open={weights !== null}
        onClose={() => setWeights(null)}
        title="وزن نمره‌ها در این کلاس"
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setWeights(null)}>
              انصراف
            </button>
            <button type="submit" form="weights-form" className="btn pri" disabled={busy || sum !== 100}>
              ذخیره
            </button>
          </>
        }
      >
        {weights ? (
          <form id="weights-form" className="col gap-m" onSubmit={(e) => void saveWeights(e)}>
            <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 3, ["--cm" as string]: 3, gap: 12 }}>
              {(
                [
                  ["a", "حضور"],
                  ["h", "تکالیف"],
                  ["q", "آزمون‌ها"],
                ] as Array<["a" | "h" | "q", string]>
              ).map(([k, t]) => (
                <Field key={k} label={`${t} (٪)`}>
                  <input className="inp num" type="number" min={0} max={100} step={5} value={weights[k]} onChange={(e) => setWeights({ ...weights, [k]: e.target.value })} />
                </Field>
              ))}
            </div>
            <span className={sum === 100 ? "xs mut" : "errmsg"}>جمع: {fa(sum)} از ۱۰۰</span>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
