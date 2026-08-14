"use client";

import Link from "next/link";
import { useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  ATTENDANCE_STATUS_LABELS,
  ATTENDANCE_STATUSES,
  type AttendanceStatus,
  type AttendanceSuggestionRow,
  type AttendanceSuggestions,
  type OccurrenceAttendanceRoster,
} from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

function statusLabel(status: string | null | undefined) {
  if (!status) return "—";
  return ATTENDANCE_STATUS_LABELS[status as AttendanceStatus] ?? status;
}

export default function OccurrenceAttendancePage() {
  const params = useParams();
  const occurrenceId = String(params.occurrenceId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canMark = role === "Teacher" || hasStaffAccess(role);

  const [message, setMessage] = useState("");
  const [busyKey, setBusyKey] = useState<string | null>(null);
  const [suggestions, setSuggestions] = useState<AttendanceSuggestions | null>(
    null
  );

  const { data, isLoading, isError, refetch } =
    useGetData<OccurrenceAttendanceRoster>({
      url: `Attendance?occurrenceId=${encodeURIComponent(occurrenceId)}`,
      id: occurrenceId,
      skip: !occurrenceId || !canMark,
    });
  const [cud] = useCUDDataMutation();

  const roster = data?.data;
  const rows = useMemo(() => roster?.rows ?? [], [roster]);
  const suggestionByStudent = useMemo(() => {
    const map = new Map<number, AttendanceSuggestionRow>();
    for (const row of suggestions?.rows ?? []) {
      map.set(row.studentUserId, row);
    }
    return map;
  }, [suggestions]);

  async function mark(studentUserId: number, status: AttendanceStatus) {
    if (!canMark) return;
    setMessage("");
    setBusyKey(`${studentUserId}-${status}`);
    try {
      const res = await cud({
        url: "Attendance",
        method: "PUT",
        body: {
          occurrenceId: Number(occurrenceId),
          studentUserId,
          status,
        },
      }).unwrap();
      if (res.isSuccess) {
        await refetch();
        setMessage(`ثبت شد: ${statusLabel(status)}`);
      } else {
        setMessage(res.error || "ثبت حضور ناموفق بود.");
      }
    } catch {
      setMessage("خطا در ثبت حضور.");
    } finally {
      setBusyKey(null);
    }
  }

  async function loadSuggestions() {
    if (!canMark) return;
    setMessage("");
    setBusyKey("suggest");
    try {
      const res = await cud({
        url: `Attendance/suggestions?occurrenceId=${encodeURIComponent(occurrenceId)}`,
        method: "GET",
      }).unwrap();
      if (res.isSuccess && res.data) {
        setSuggestions(res.data as AttendanceSuggestions);
        setMessage("پیشنهاد از جلسه زنده بارگذاری شد — هنوز نهایی نیست.");
      } else {
        setSuggestions(null);
        setMessage(res.error || "پیشنهادی در دسترس نیست.");
      }
    } catch {
      setSuggestions(null);
      setMessage("خطا در دریافت پیشنهاد.");
    } finally {
      setBusyKey(null);
    }
  }

  async function confirmSuggestions() {
    if (!canMark || !suggestions) return;
    setMessage("");
    setBusyKey("confirm");
    try {
      const res = await cud({
        url: "Attendance/confirm-suggestions",
        method: "POST",
        body: { occurrenceId: Number(occurrenceId) },
      }).unwrap();
      if (res.isSuccess && res.data) {
        const result = res.data as {
          appliedCount?: number;
          skippedManualCount?: number;
        };
        await refetch();
        setSuggestions(null);
        setMessage(
          `تأیید شد: ${result.appliedCount ?? 0} نفر` +
            (result.skippedManualCount
              ? ` · ${result.skippedManualCount} دستی حفظ شد`
              : "")
        );
      } else {
        setMessage(res.error || "تأیید پیشنهاد ناموفق بود.");
      }
    } catch {
      setMessage("خطا در تأیید پیشنهاد.");
    } finally {
      setBusyKey(null);
    }
  }

  if (!canMark) {
    return (
      <DashboardLayout title="حضور و غیاب">
        <p className="text-sm text-[var(--color-danger)]">
          فقط مدرس کلاس یا Staff می‌تواند حضور را ثبت کند.
        </p>
        <Link
          href="/dashboard/calendar"
          className="mt-4 inline-block text-sm text-[var(--color-navy)] underline"
        >
          بازگشت به تقویم
        </Link>
      </DashboardLayout>
    );
  }

  const title =
    roster?.classTitle?.trim() ||
    (roster ? `کلاس ${roster.classId}` : "حضور و غیاب");

  return (
    <DashboardLayout title={`حضور — ${title}`}>
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <Link
          href="/dashboard/calendar"
          className="text-sm text-[var(--color-navy)] underline"
        >
          ← تقویم
        </Link>
        {roster ? (
          <span className="text-sm text-[var(--color-ink-muted)]">
            جلسه #{roster.occurrenceId} ·{" "}
            {new Date(roster.startsAtUtc).toLocaleString("fa-IR")}
          </span>
        ) : null}
      </div>

      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        ثبت دستی یا پیشنهاد از حضور در LiveSession. پیشنهاد تا تأیید معلم نهایی
        نمی‌شود و علامت Manual را بازنویسی نمی‌کند.
      </p>

      <div className="mb-4 flex flex-wrap gap-2">
        <Button
          size="sm"
          variant="outline"
          disabled={busyKey === "suggest"}
          onClick={() => void loadSuggestions()}
        >
          {busyKey === "suggest" ? "…" : "پیشنهاد از جلسه زنده"}
        </Button>
        {suggestions ? (
          <Button
            size="sm"
            disabled={busyKey === "confirm"}
            onClick={() => void confirmSuggestions()}
          >
            {busyKey === "confirm" ? "…" : "تأیید پیشنهادها"}
          </Button>
        ) : null}
      </div>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت لیست حضور ناموفق بود.
        </p>
      ) : rows.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          دانش‌آموز Active برای این جلسه نیست.
        </p>
      ) : (
        <div className="space-y-3 rounded-2xl border border-[var(--color-border)] bg-white p-3">
          {rows.map((row) => {
            const suggestion = suggestionByStudent.get(row.studentUserId);
            return (
              <div
                key={row.studentUserId}
                className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] py-3 last:border-b-0"
              >
                <div>
                  <p className="font-medium text-[var(--color-ink)]">
                    {row.studentName}
                  </p>
                  <p className="text-sm text-[var(--color-ink-muted)]">
                    {row.studentEmail}
                    {" · "}
                    وضعیت فعلی: {statusLabel(row.status)}
                    {row.source ? ` (${row.source})` : ""}
                  </p>
                  {suggestion ? (
                    <p className="mt-1 text-sm text-[var(--color-navy)]">
                      پیشنهاد: {statusLabel(suggestion.suggestedStatus)}
                      {" · "}
                      {suggestion.presentSeconds}s / آستانه{" "}
                      {suggestion.thresholdSeconds}s
                      {!suggestion.willApply && suggestion.skipReason
                        ? ` — ${suggestion.skipReason}`
                        : ""}
                    </p>
                  ) : null}
                </div>
                <div className="flex flex-wrap gap-2">
                  {ATTENDANCE_STATUSES.map((status) => {
                    const key = `${row.studentUserId}-${status}`;
                    const selected = row.status === status;
                    return (
                      <Button
                        key={status}
                        size="sm"
                        variant={selected ? "primary" : "outline"}
                        disabled={busyKey === key}
                        onClick={() => void mark(row.studentUserId, status)}
                      >
                        {busyKey === key ? "…" : statusLabel(status)}
                      </Button>
                    );
                  })}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </DashboardLayout>
  );
}
