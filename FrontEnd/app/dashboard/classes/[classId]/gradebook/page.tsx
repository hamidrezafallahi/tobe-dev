"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState, type FormEvent } from "react";

import ClassHead from "@components/shell/ClassHead";
import DashShell from "@components/shell/DashShell";
import DataTable from "@components/ui/DataTable";
import { Av, Empty, ErrorNote, Field, Icon, LoadingCards, Pill } from "@components/ui/kit";
import { Modal, useToast } from "@components/ui/overlay";
import { downloadApiFile } from "@lib/download";
import { errorText } from "@lib/errors";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useAction, useApi } from "@lib/useApi";
import { hasStaffAccess } from "@lib/utils";
import type { ClassGradebook, CompletionEligibilityItem, GradebookRow } from "@models/index";
import { useAppSelector } from "@store/index";

const SOURCE_KEY: Record<string, MessageKey> = { Class: "gradebook.source.Class", Course: "gradebook.source.Course", Default: "gradebook.source.Default" };

export default function ClassGradebookPage() {
  const { t, pct } = useI18n();
  const p = (v?: number | null) => (v == null ? "—" : pct(Math.round(v)));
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
    const r = await run("Gradebook/weights", "PUT", { classId, attendancePercent: Number(weights.a), homeworkPercent: Number(weights.h), quizzesPercent: Number(weights.q) }, t("gradebook.weightsSaved"));
    if (r.ok) {
      setWeights(null);
      void book.refetch();
    }
  }
  async function download(path: string, name: string, key: string) {
    setDownloading(key);
    const failure = await downloadApiFile(path, name);
    setDownloading(null);
    if (failure) toast(errorText(failure), true);
  }
  async function issue(enrollmentId: number) {
    const r = await run<{ serialNumber?: string }>("Certificates/completion", "POST", { enrollmentId });
    if (r.ok) {
      toast(r.data?.serialNumber ? t("gradebook.issuedSerial", { serial: r.data.serialNumber }) : t("gradebook.issued"));
      void elig.refetch();
    }
  }

  const certCell = (r: GradebookRow) => {
    const e = eligBy.get(r.studentUserId);
    if (e?.certificateId)
      return (
        <button type="button" className="btn ghost xs" disabled={downloading === `c${e.certificateId}`} onClick={() => void download(`Certificates/${e.certificateId}/certificate.pdf`, `certificate-${e.serialNumber ?? e.certificateId}.pdf`, `c${e.certificateId}`)}>
          <Icon name="award" size="s" />
          <span className="tabular-nums ltr">{e.serialNumber ?? "PDF"}</span>
        </button>
      );
    if (e?.eligible)
      return staff ? (
        <button type="button" className="btn soft xs" disabled={busy} onClick={() => void issue(e.enrollmentId)}>
          {t("gradebook.issue")}
        </button>
      ) : (
        <Pill tone="ok">{t("gradebook.eligible")}</Pill>
      );
    // Only a Completed enrollment can be certified; point staff to where that happens.
    if (staff && e && !e.enrollmentCompleted && e.attendanceMet && e.finalGradeMet)
      return (
        <Link className="lnk sm" href={`/dashboard/classes/${classId}/enrollments`} title={t("gradebook.completeHint")}>
          {t("gradebook.completeFirst")}
        </Link>
      );
    const attOk = (r.attendancePercent ?? 0) >= reqAtt;
    const finOk = r.finalPercent >= reqFinal;
    if (attOk && finOk) return <Pill tone="ok">{t("gradebook.eligible")}</Pill>;
    return <Pill tone="bad">{!finOk ? t("gradebook.atRisk") : t("gradebook.lowAttendance")}</Pill>;
  };

  return (
    <DashShell title={t("gradebook.title")} back="/dashboard">
      <ClassHead classId={classId} active="gradebook" />
      {!canView ? (
        <Empty icon="lock" title={t("gradebook.noAccess")} />
      ) : book.isLoading ? (
        <LoadingCards n={2} />
      ) : book.error ? (
        <ErrorNote text={book.error} onRetry={() => void book.refetch()} />
      ) : (
        <>
          <div className="flex items-center justify-between flex-wrap gap-4">
            <div className="flex items-center flex-wrap gap-2">
              {(
                [
                  ["gradebook.attendance", w?.attendancePercent],
                  ["gradebook.homework", w?.homeworkPercent],
                  ["gradebook.quizzes", w?.quizzesPercent],
                ] as Array<[MessageKey, number | undefined]>
              ).map(([label, v]) => (
                <span key={label} className="pill navy" style={{ height: 30, fontSize: 13 }}>
                  {t(label)} <b>{p(v)}</b>
                </span>
              ))}
              <span className="xs mut">{SOURCE_KEY[w?.source ?? "Default"] ? t(SOURCE_KEY[w?.source ?? "Default"]) : ""}</span>
              <button type="button" className="lnk sm" onClick={() => setWeights({ a: String(w?.attendancePercent ?? 20), h: String(w?.homeworkPercent ?? 40), q: String(w?.quizzesPercent ?? 40) })}>
                {t("gradebook.editWeights")}
              </button>
            </div>
            {staff ? (
              <button type="button" className="btn sec sm" disabled={downloading === "csv"} onClick={() => void download(`Gradebook/report.csv?classId=${classId}`, `gradebook-class-${classId}.csv`, "csv")}>
                <Icon name="download" size="s" />
                {t("gradebook.csv")}
              </button>
            ) : null}
          </div>
          <DataTable
            rows={rows}
            rowKey={(r) => r.studentUserId}
            empty={<Empty icon="users" title={t("gradebook.empty")} />}
            columns={[
              {
                header: t("gradebook.colStudent"),
                cell: (r) => (
                  <span className="flex items-center gap-2">
                    <Av name={r.studentName} size="s" />
                    <b className="sm">{r.studentName}</b>
                    {r.enrollmentStatus === "Completed" ? <Pill tone="navy">{t("gradebook.completed")}</Pill> : null}
                  </span>
                ),
              },
              { header: t("gradebook.attendance"), end: true, cell: (r) => <span className="tabular-nums" title={t("gradebook.sessionsOf", { done: r.presentOrExcusedCount, total: r.occurrenceCount })}>{p(r.attendancePercent)}</span> },
              { header: t("gradebook.homework"), end: true, cell: (r) => <span className="tabular-nums" title={t("gradebook.assignmentsOf", { done: r.gradedAssignmentCount, total: r.assignmentCount })}>{p(r.homeworkPercent)}</span> },
              { header: t("gradebook.quizzes"), end: true, cell: (r) => <span className="tabular-nums" title={t("gradebook.quizzesOf", { done: r.completedQuizCount, total: r.quizCount })}>{p(r.quizPercent)}</span> },
              { header: t("gradebook.final"), end: true, cell: (r) => <b className="tabular-nums" style={{ color: r.finalPercent < reqFinal ? "var(--bad)" : "var(--ink)" }}>{p(r.finalPercent)}</b> },
              { header: t("gradebook.certificate"), cell: certCell },
            ]}
          />
          <p className="xs mut">
            {t("gradebook.threshold", { att: pct(reqAtt), final: pct(reqFinal) })}
          </p>
        </>
      )}

      <Modal
        open={weights !== null}
        onClose={() => setWeights(null)}
        title={t("gradebook.weightsTitle")}
        footer={
          <>
            <button type="button" className="btn ghost" onClick={() => setWeights(null)}>
              {t("common.cancel")}
            </button>
            <button type="submit" form="weights-form" className="btn pri" disabled={busy || sum !== 100}>
              {t("common.save")}
            </button>
          </>
        }
      >
        {weights ? (
          <form id="weights-form" className="flex flex-col gap-4" onSubmit={(e) => void saveWeights(e)}>
            <div className="grid grid-cols-3 gap-3">
              {(
                [
                  ["a", "gradebook.attendance"],
                  ["h", "gradebook.homework"],
                  ["q", "gradebook.quizzes"],
                ] as Array<["a" | "h" | "q", MessageKey]>
              ).map(([k, label]) => (
                <Field key={k} label={t("gradebook.percentField", { label: t(label) })}>
                  <input className="inp tabular-nums" type="number" min={0} max={100} step={5} value={weights[k]} onChange={(e) => setWeights({ ...weights, [k]: e.target.value })} />
                </Field>
              ))}
            </div>
            <span className={sum === 100 ? "xs mut" : "errmsg"}>{t("gradebook.sum", { sum, total: 100 })}</span>
          </form>
        ) : null}
      </Modal>
    </DashShell>
  );
}
