"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { PlacementAdmission } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type StudentOption = {
  id: number;
  fullName: string;
  email: string;
  role?: string;
};

export default function PlacementAdmitPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canAdmit = hasStaffAccess(role);

  const [studentUserId, setStudentUserId] = useState("");
  const [message, setMessage] = useState("");
  const [busyId, setBusyId] = useState<string | null>(null);

  const { data: usersData } = useGetData<StudentOption[]>({
    url: "Users?role=Student",
    skip: !canAdmit,
  });
  const students = Array.isArray(usersData?.data) ? usersData.data : [];

  const suggestionsUrl = studentUserId
    ? `Placement/suggestions?studentUserId=${encodeURIComponent(studentUserId)}`
    : "Placement/suggestions";
  const { data, isLoading, refetch } = useGetData<PlacementAdmission>({
    url: suggestionsUrl,
    id: studentUserId || "none",
    skip: !canAdmit || !studentUserId,
  });
  const [cud] = useCUDDataMutation();

  const admission = data?.data;
  const classes = useMemo(
    () => admission?.suggestedClasses ?? [],
    [admission]
  );

  async function enroll(classId: number) {
    if (!studentUserId) return;
    setMessage("");
    setBusyId(String(classId));
    try {
      const res = await cud({
        url: `Classes/${classId}/enroll`,
        method: "POST",
        body: { studentUserId: Number(studentUserId) },
      }).unwrap();
      if (res.isSuccess) {
        setMessage("ثبت‌نام انجام شد.");
        await refetch();
      } else {
        setMessage(res.error || "ثبت‌نام ناموفق بود.");
      }
    } catch (err) {
      const error =
        err && typeof err === "object" && "data" in err
          ? (err as { data?: { error?: string } }).data?.error
          : undefined;
      setMessage(error || "خطا در ثبت‌نام.");
    } finally {
      setBusyId(null);
    }
  }

  if (!canAdmit) {
    return (
      <DashboardLayout title="پذیرش از سطح‌سنجی">
        <p className="text-sm text-[var(--color-danger)]">
          فقط Staff می‌تواند از نتیجهٔ placement کلاس پیشنهاد دهد.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="پذیرش: placement → کلاس">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        آخرین RecommendedLevel دانش‌آموز را ببینید و در کلاس هم‌سطح ثبت‌نام
        کنید. تصمیم نهایی با Staff است.
      </p>

      <div className="mb-4 flex flex-wrap items-end gap-3">
        <label className="text-sm">
          <span className="mb-1 block text-[var(--color-ink-muted)]">
            دانش‌آموز
          </span>
          <select
            className="w-full min-w-0 rounded-lg border border-[var(--color-border)] px-3 py-2"
            value={studentUserId}
            onChange={(e) => {
              setStudentUserId(e.target.value);
              setMessage("");
            }}
          >
            <option value="">انتخاب…</option>
            {students.map((s) => (
              <option key={s.id} value={s.id}>
                {s.fullName} ({s.email})
              </option>
            ))}
          </select>
        </label>
        <Link
          href="/dashboard/placement"
          className="text-sm text-[var(--color-navy)] underline"
        >
          آزمون سطح‌سنجی
        </Link>
      </div>

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      {!studentUserId ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          دانش‌آموز را انتخاب کنید.
        </p>
      ) : isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : !admission?.latestAttempt ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          این دانش‌آموز هنوز آزمون تکمیل‌شده ندارد.
        </p>
      ) : (
        <div className="space-y-4">
          <div className="rounded-2xl border border-[var(--color-border)] bg-white p-4">
            <p className="font-medium text-[var(--color-ink)]">
              {admission.studentName}
            </p>
            <p className="text-sm text-[var(--color-ink-muted)]">
              سطح پیشنهادی:{" "}
              <strong>{admission.latestAttempt.recommendedLevel}</strong>
              {admission.latestAttempt.rawScore != null
                ? ` · ${admission.latestAttempt.rawScore}/${admission.latestAttempt.totalQuestions}`
                : ""}
            </p>
          </div>

          {classes.length === 0 ? (
            <p className="text-sm text-[var(--color-ink-muted)]">
              کلاس فعالی با سطح {admission.latestAttempt.recommendedLevel}{" "}
              نیست. کلاس هم‌سطح بسازید سپس اینجا ثبت‌نام کنید.
            </p>
          ) : (
            <div className="space-y-3 rounded-2xl border border-[var(--color-border)] bg-white p-3">
              {classes.map((cls) => {
                const canEnroll =
                  !cls.alreadyEnrolled &&
                  !cls.termClosed &&
                  cls.seatsRemaining > 0;
                return (
                  <div
                    key={cls.classId}
                    className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border)] py-3 last:border-b-0"
                  >
                    <div>
                      <p className="font-medium text-[var(--color-ink)]">
                        {cls.title}
                      </p>
                      <p className="text-sm text-[var(--color-ink-muted)]">
                        {cls.level}
                        {cls.termName ? ` · ${cls.termName}` : ""}
                        {` · ${cls.enrollmentCount}/${cls.capacity} نفر`}
                      </p>
                    </div>
                    <div className="flex gap-2">
                      <Link
                        href={`/dashboard/classes/${cls.classId}/enrollments`}
                      >
                        <Button size="sm" variant="outline">
                          ثبت‌نام‌ها
                        </Button>
                      </Link>
                      <Button
                        size="sm"
                        disabled={!canEnroll || busyId === String(cls.classId)}
                        onClick={() => void enroll(cls.classId)}
                      >
                        {cls.alreadyEnrolled
                          ? "قبلاً ثبت‌نام شده"
                          : busyId === String(cls.classId)
                            ? "…"
                            : "ثبت‌نام در این کلاس"}
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      )}
    </DashboardLayout>
  );
}
