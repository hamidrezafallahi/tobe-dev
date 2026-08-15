"use client";

import Link from "next/link";
import { FormEvent, useEffect, useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassGradebook, CompletionEligibilityItem } from "@models/index";
import { browserApiBaseUrl } from "@lib/api";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

function pct(value: number | null | undefined) {
  return value == null ? "—" : `${value}%`;
}

function weightSourceLabel(source?: string) {
  switch (source) {
    case "Class":
      return "وزن این کلاس";
    case "Course":
      return "وزن ارث‌بری از دوره";
    default:
      return "وزن پیش‌فرض DOMAIN";
  }
}

export default function ClassGradebookPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasStaffAccess(role) || role === "Teacher";
  const canExportCsv = hasStaffAccess(role);
  const canIssueCompletion = hasStaffAccess(role);

  const [attendance, setAttendance] = useState("20");
  const [homework, setHomework] = useState("40");
  const [quizzes, setQuizzes] = useState("40");
  const [message, setMessage] = useState("");
  const [csvBusy, setCsvBusy] = useState(false);
  const [busyId, setBusyId] = useState<string | null>(null);

  const { data, isLoading, isError, refetch } = useGetData<ClassGradebook>({
    url: `Gradebook?classId=${encodeURIComponent(classId)}`,
    id: `gradebook-${classId}`,
    skip: !classId || !canView,
  });
  const {
    data: completionData,
    isLoading: completionLoading,
    refetch: refetchCompletion,
  } = useGetData<CompletionEligibilityItem[]>({
    url: `Certificates/completion-eligibility?classId=${encodeURIComponent(classId)}`,
    id: `completion-elig-${classId}`,
    skip: !classId || !canIssueCompletion,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();

  const book = data?.data;
  const rows = useMemo(() => book?.rows ?? [], [book]);
  const weights = book?.weights;
  const completionRows = useMemo(
    () => (Array.isArray(completionData?.data) ? completionData.data : []),
    [completionData]
  );

  useEffect(() => {
    if (!weights) return;
    setAttendance(String(weights.attendancePercent));
    setHomework(String(weights.homeworkPercent));
    setQuizzes(String(weights.quizzesPercent));
  }, [weights]);

  const sum =
    Number(attendance || 0) + Number(homework || 0) + Number(quizzes || 0);

  async function onSaveWeights(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const attendancePercent = Number(attendance);
    const homeworkPercent = Number(homework);
    const quizzesPercent = Number(quizzes);
    if (
      !Number.isInteger(attendancePercent) ||
      !Number.isInteger(homeworkPercent) ||
      !Number.isInteger(quizzesPercent) ||
      attendancePercent < 0 ||
      homeworkPercent < 0 ||
      quizzesPercent < 0 ||
      attendancePercent + homeworkPercent + quizzesPercent !== 100
    ) {
      setMessage("وزن‌ها باید عدد صحیح نامنفی باشند و جمع آن‌ها دقیقاً ۱۰۰ شود.");
      return;
    }
    const result = await cud({
      url: "Gradebook/weights",
      method: "PUT",
      body: {
        classId: Number(classId),
        attendancePercent,
        homeworkPercent,
        quizzesPercent,
      },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setMessage("وزن‌ها ذخیره شد.");
      await refetch();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ذخیره وزن ناموفق بود.");
    }
  }

  async function downloadCsv() {
    if (!canExportCsv || !classId) return;
    setMessage("");
    setCsvBusy(true);
    try {
      const res = await fetch(
        `${browserApiBaseUrl}/Gradebook/report.csv?classId=${encodeURIComponent(classId)}`,
        { credentials: "include" }
      );
      if (!res.ok) {
        setMessage("دانلود CSV ناموفق بود.");
        return;
      }
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `gradebook-class-${classId}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      setMessage("CSV دانلود شد.");
    } catch {
      setMessage("خطا در دانلود CSV.");
    } finally {
      setCsvBusy(false);
    }
  }

  async function issueCompletion(enrollmentId: number) {
    if (!canIssueCompletion) return;
    setMessage("");
    setBusyId(`issue-${enrollmentId}`);
    try {
      const result = await cud({
        url: "Certificates/completion",
        method: "POST",
        body: { enrollmentId },
      });
      if ("data" in result && result.data?.isSuccess) {
        const serial = (result.data.data as { serialNumber?: string } | null)?.serialNumber;
        setMessage(serial ? `گواهی اتمام صادر شد: ${serial}` : "گواهی اتمام صادر شد.");
        await refetchCompletion?.();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "صدور گواهی اتمام ناموفق بود.");
      }
    } catch {
      setMessage("خطا در صدور گواهی اتمام.");
    } finally {
      setBusyId(null);
    }
  }

  async function downloadCertificate(certificateId: number, serial: string) {
    setMessage("");
    setBusyId(`pdf-${certificateId}`);
    try {
      const res = await fetch(
        `${browserApiBaseUrl}/Certificates/${certificateId}/certificate.pdf`,
        { credentials: "include" }
      );
      if (!res.ok) {
        setMessage("دانلود PDF ناموفق بود.");
        return;
      }
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `certificate-${serial}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      setMessage("PDF گواهی دانلود شد.");
    } catch {
      setMessage("خطا در دانلود PDF.");
    } finally {
      setBusyId(null);
    }
  }

  if (!canView) {
    return (
      <DashboardLayout title="کارنامه کلاس">
        <p className="text-sm text-[var(--color-danger)]">
          فقط معلم کلاس یا Staff می‌تواند کارنامه را ببیند.
        </p>
        <Link
          href="/dashboard/classes"
          className="mt-4 inline-block text-sm text-[var(--color-navy)] underline"
        >
          بازگشت به کلاس‌ها
        </Link>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title={`کارنامه — ${book?.classTitle ?? classId}`}>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <Link href="/dashboard/classes">
          <Button size="sm" variant="outline">
            کلاس‌ها
          </Button>
        </Link>
        {canExportCsv ? (
          <Button size="sm" disabled={csvBusy} onClick={() => void downloadCsv()}>
            {csvBusy ? "…" : "دانلود CSV"}
          </Button>
        ) : null}
      </div>

      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        {weightSourceLabel(weights?.source)}: حضور {weights?.attendancePercent ?? 20}% ·
        تکلیف {weights?.homeworkPercent ?? 40}% · آزمون {weights?.quizzesPercent ?? 40}%.
        دستهٔ خالی صفر حساب می‌شود. اولویت: کلاس، سپس دوره، سپس پیش‌فرض ۲۰/۴۰/۴۰.
        {canExportCsv
          ? " خروجی CSV برای Staff است (بدون SIS)."
          : ""}
      </p>

      <form
        onSubmit={onSaveWeights}
        className="mb-6 grid gap-3 rounded-2xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-4"
      >
        <label className="text-sm">
          حضور %
          <input
            type="number"
            min={0}
            max={100}
            className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={attendance}
            onChange={(e) => setAttendance(e.target.value)}
          />
        </label>
        <label className="text-sm">
          تکلیف %
          <input
            type="number"
            min={0}
            max={100}
            className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={homework}
            onChange={(e) => setHomework(e.target.value)}
          />
        </label>
        <label className="text-sm">
          آزمون %
          <input
            type="number"
            min={0}
            max={100}
            className="mt-1 w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={quizzes}
            onChange={(e) => setQuizzes(e.target.value)}
          />
        </label>
        <div className="flex items-end">
          <Button type="submit" size="sm" disabled={saving}>
            {saving ? "در حال ذخیره…" : `ذخیره وزن‌ها (${sum})`}
          </Button>
        </div>
        {message ? (
          <p className="sm:col-span-4 text-sm text-[var(--color-ink-muted)]">{message}</p>
        ) : null}
      </form>

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت کارنامه ناموفق بود.
        </p>
      ) : rows.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          دانش‌آموز Active در این کلاس نیست.
        </p>
      ) : (
        <div className="overflow-x-auto rounded-2xl border border-[var(--color-border)] bg-white">
          <table className="min-w-full text-right text-sm">
            <thead className="border-b border-[var(--color-border)] bg-black/5">
              <tr>
                <th className="px-3 py-2 font-medium">دانش‌آموز</th>
                <th className="px-3 py-2 font-medium">حضور</th>
                <th className="px-3 py-2 font-medium">تکلیف</th>
                <th className="px-3 py-2 font-medium">آزمون</th>
                <th className="px-3 py-2 font-medium">نمره نهایی</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr
                  key={row.studentUserId}
                  className="border-b border-[var(--color-border)] last:border-0"
                >
                  <td className="px-3 py-2">
                    <p className="font-medium text-[var(--color-ink)]">
                      {row.studentName}
                    </p>
                    <p className="text-xs text-[var(--color-ink-muted)]">
                      {row.studentEmail}
                    </p>
                  </td>
                  <td className="px-3 py-2">
                    {pct(row.attendancePercent)}
                    <span className="ms-1 text-xs text-[var(--color-ink-muted)]">
                      ({row.presentOrExcusedCount}/{row.occurrenceCount})
                    </span>
                  </td>
                  <td className="px-3 py-2">
                    {pct(row.homeworkPercent)}
                    <span className="ms-1 text-xs text-[var(--color-ink-muted)]">
                      ({row.gradedAssignmentCount}/{row.assignmentCount})
                    </span>
                  </td>
                  <td className="px-3 py-2">
                    {pct(row.quizPercent)}
                    <span className="ms-1 text-xs text-[var(--color-ink-muted)]">
                      ({row.completedQuizCount}/{row.quizCount})
                    </span>
                  </td>
                  <td className="px-3 py-2 font-semibold">{row.finalPercent}%</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {canIssueCompletion ? (
        <section className="mt-8 space-y-3">
          <h2 className="text-base font-semibold text-[var(--color-ink)]">
            گواهی اتمام دوره (P087)
          </h2>
          <p className="text-sm text-[var(--color-ink-muted)]">
            صدور مشروط: وضعیت Completed + حضور حداقل + نمره نهایی حداقل. ابتدا در
            ثبت‌نام‌ها enrollment را Complete کنید.
          </p>
          {completionLoading ? (
            <p className="text-sm text-[var(--color-ink-muted)]">در حال محاسبه واجدین…</p>
          ) : completionRows.length === 0 ? (
            <p className="text-sm text-[var(--color-ink-muted)]">
              دانش‌آموز Active/Completed برای گواهی نیست.
            </p>
          ) : (
            <div className="overflow-x-auto rounded-2xl border border-[var(--color-border)] bg-white">
              <table className="min-w-full text-right text-sm">
                <thead className="border-b border-[var(--color-border)] bg-black/5">
                  <tr>
                    <th className="px-3 py-2 font-medium">دانش‌آموز</th>
                    <th className="px-3 py-2 font-medium">وضعیت</th>
                    <th className="px-3 py-2 font-medium">حضور</th>
                    <th className="px-3 py-2 font-medium">نمره نهایی</th>
                    <th className="px-3 py-2 font-medium">سریال</th>
                    <th className="px-3 py-2 font-medium">عملیات</th>
                  </tr>
                </thead>
                <tbody>
                  {completionRows.map((row) => (
                    <tr
                      key={row.enrollmentId}
                      className="border-b border-[var(--color-border)] last:border-0"
                    >
                      <td className="px-3 py-2">
                        <p className="font-medium">{row.studentName}</p>
                        <p className="text-xs text-[var(--color-ink-muted)]">
                          {row.studentEmail}
                        </p>
                      </td>
                      <td className="px-3 py-2">{row.enrollmentStatus}</td>
                      <td className="px-3 py-2 whitespace-nowrap">
                        {row.attendancePercent}% ({row.presentOrExcusedCount}/
                        {row.occurrenceCount})
                        {!row.attendanceMet ? (
                          <span className="ms-1 text-xs text-[var(--color-danger)]">
                            &lt;{row.requiredAttendancePercent}%
                          </span>
                        ) : null}
                      </td>
                      <td className="px-3 py-2 whitespace-nowrap">
                        {row.finalPercent}%
                        {!row.finalGradeMet ? (
                          <span className="ms-1 text-xs text-[var(--color-danger)]">
                            &lt;{row.requiredFinalPercent}%
                          </span>
                        ) : null}
                      </td>
                      <td className="px-3 py-2 font-mono text-xs">
                        {row.serialNumber ?? "—"}
                      </td>
                      <td className="px-3 py-2">
                        {row.certificateId ? (
                          <Button
                            size="sm"
                            variant="outline"
                            disabled={busyId === `pdf-${row.certificateId}`}
                            onClick={() =>
                              void downloadCertificate(
                                row.certificateId!,
                                row.serialNumber ?? String(row.certificateId)
                              )
                            }
                          >
                            PDF
                          </Button>
                        ) : (
                          <Button
                            size="sm"
                            disabled={
                              !row.eligible || busyId === `issue-${row.enrollmentId}`
                            }
                            onClick={() => void issueCompletion(row.enrollmentId)}
                          >
                            {busyId === `issue-${row.enrollmentId}`
                              ? "…"
                              : row.eligible
                                ? "صدور گواهی"
                                : !row.enrollmentCompleted
                                  ? "نیاز به Completed"
                                  : "غیرواجد"}
                          </Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      ) : null}
    </DashboardLayout>
  );
}
