"use client";

import Link from "next/link";
import { useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  ATTENDANCE_STATUS_LABELS,
  type AttendanceStatus,
  type CertificateEligibilityItem,
  type ClassAttendanceReport,
} from "@models/index";
import { browserApiBaseUrl } from "@lib/api";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

function statusLabel(status: string | null | undefined) {
  if (!status) return "—";
  return ATTENDANCE_STATUS_LABELS[status as AttendanceStatus] ?? status;
}

export default function ClassAttendanceReportPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canView = hasStaffAccess(role);

  const [csvBusy, setCsvBusy] = useState(false);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState("");

  const { data, isLoading, isError } = useGetData<ClassAttendanceReport>({
    url: `Attendance/report?classId=${encodeURIComponent(classId)}`,
    id: `report-${classId}`,
    skip: !classId || !canView,
  });

  const {
    data: eligibilityData,
    isLoading: eligibilityLoading,
    refetch: refetchEligibility,
  } = useGetData<CertificateEligibilityItem[]>({
    url: `Certificates/eligibility?classId=${encodeURIComponent(classId)}`,
    id: `cert-elig-${classId}`,
    skip: !classId || !canView,
  });

  const [issueCert] = useCUDDataMutation();

  const report = data?.data;
  const rows = useMemo(() => report?.rows ?? [], [report]);
  const eligibility = useMemo(
    () => (Array.isArray(eligibilityData?.data) ? eligibilityData.data : []),
    [eligibilityData]
  );

  async function downloadCsv() {
    if (!canView || !classId) return;
    setMessage("");
    setCsvBusy(true);
    try {
      const res = await fetch(
        `${browserApiBaseUrl}/Attendance/report.csv?classId=${encodeURIComponent(classId)}`,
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
      a.download = `attendance-class-${classId}.csv`;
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

  async function issueAttendance(enrollmentId: number) {
    if (!canView) return;
    setMessage("");
    setBusyId(`issue-${enrollmentId}`);
    try {
      const result = await issueCert({
        url: "Certificates/attendance",
        method: "POST",
        body: { enrollmentId },
      });
      if ("data" in result && result.data?.isSuccess) {
        const serial = (result.data.data as { serialNumber?: string } | null)?.serialNumber;
        setMessage(serial ? `گواهی صادر شد: ${serial}` : "گواهی صادر شد.");
        await refetchEligibility?.();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "صدور گواهی ناموفق بود.");
      }
    } catch {
      setMessage("خطا در صدور گواهی حضور.");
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
      <DashboardLayout title="گزارش حضور">
        <p className="text-sm text-[var(--color-danger)]">
          فقط Staff می‌تواند گزارش حضور کلاس را ببیند.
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
    <DashboardLayout title={`گزارش حضور — ${report?.classTitle ?? classId}`}>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <Link
          href="/dashboard/classes"
          className="text-sm text-[var(--color-navy)] underline"
        >
          ← کلاس‌ها
        </Link>
        <Link
          href={`/dashboard/classes/${classId}/enrollments`}
          className="text-sm text-[var(--color-navy)] underline"
        >
          ثبت‌نام‌ها
        </Link>
        <Button
          size="sm"
          disabled={csvBusy || rows.length === 0}
          onClick={() => void downloadCsv()}
        >
          {csvBusy ? "…" : "دانلود CSV"}
        </Button>
      </div>

      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        جدول حضور دانش‌آموزان Active روی Occurrenceهای کلاس (غیرلغو). برای
        خروجی اکسل/شیت از CSV استفاده کنید.
      </p>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {report ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">
          {report.occurrenceCount} جلسه · {report.studentCount} دانش‌آموز ·{" "}
          {rows.length} ردیف
        </p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت گزارش ناموفق بود.
        </p>
      ) : rows.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          ردیفی برای گزارش نیست (Occurrence یا دانش‌آموز Active لازم است).
        </p>
      ) : (
        <div className="overflow-x-auto rounded-2xl border border-[var(--color-border)] bg-white">
          <table className="min-w-full text-sm">
            <thead>
              <tr className="border-b border-[var(--color-border)] text-right text-[var(--color-ink-muted)]">
                <th className="px-3 py-2 font-medium">جلسه</th>
                <th className="px-3 py-2 font-medium">شروع (UTC)</th>
                <th className="px-3 py-2 font-medium">دانش‌آموز</th>
                <th className="px-3 py-2 font-medium">وضعیت</th>
                <th className="px-3 py-2 font-medium">منبع</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr
                  key={`${row.occurrenceId}-${row.studentUserId}`}
                  className="border-b border-[var(--color-border)] last:border-b-0"
                >
                  <td className="px-3 py-2">#{row.sequenceNo}</td>
                  <td className="px-3 py-2 whitespace-nowrap">
                    {new Date(row.startsAtUtc).toLocaleString("fa-IR")}
                  </td>
                  <td className="px-3 py-2">
                    <div>{row.studentName}</div>
                    <div className="text-xs text-[var(--color-ink-muted)]">
                      {row.studentEmail}
                    </div>
                  </td>
                  <td className="px-3 py-2">{statusLabel(row.status)}</td>
                  <td className="px-3 py-2">{row.source ?? "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <section className="mt-8 space-y-3">
        <h2 className="text-base font-semibold text-[var(--color-ink)]">
          گواهی حضور (P086)
        </h2>
        <p className="text-sm text-[var(--color-ink-muted)]">
          صدور بر اساس درصد Present+Excused روی جلسات غیرلغو. حداقل لازم از
          تنظیمات Certificates خوانده می‌شود.
        </p>
        {eligibilityLoading ? (
          <p className="text-sm text-[var(--color-ink-muted)]">در حال محاسبه واجدین…</p>
        ) : eligibility.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            دانش‌آموز Active/Completed برای گواهی نیست.
          </p>
        ) : (
          <div className="overflow-x-auto rounded-2xl border border-[var(--color-border)] bg-white">
            <table className="min-w-full text-sm">
              <thead>
                <tr className="border-b border-[var(--color-border)] text-right text-[var(--color-ink-muted)]">
                  <th className="px-3 py-2 font-medium">دانش‌آموز</th>
                  <th className="px-3 py-2 font-medium">حضور</th>
                  <th className="px-3 py-2 font-medium">حداقل</th>
                  <th className="px-3 py-2 font-medium">سریال</th>
                  <th className="px-3 py-2 font-medium">عملیات</th>
                </tr>
              </thead>
              <tbody>
                {eligibility.map((row) => (
                  <tr
                    key={row.enrollmentId}
                    className="border-b border-[var(--color-border)] last:border-b-0"
                  >
                    <td className="px-3 py-2">
                      <div>{row.studentName}</div>
                      <div className="text-xs text-[var(--color-ink-muted)]">
                        {row.studentEmail}
                      </div>
                    </td>
                    <td className="px-3 py-2 whitespace-nowrap">
                      {row.attendancePercent}٪ ({row.presentOrExcusedCount}/
                      {row.occurrenceCount})
                    </td>
                    <td className="px-3 py-2">{row.requiredAttendancePercent}٪</td>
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
                          onClick={() => void issueAttendance(row.enrollmentId)}
                        >
                          {busyId === `issue-${row.enrollmentId}`
                            ? "…"
                            : row.eligible
                              ? "صدور گواهی"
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
    </DashboardLayout>
  );
}
