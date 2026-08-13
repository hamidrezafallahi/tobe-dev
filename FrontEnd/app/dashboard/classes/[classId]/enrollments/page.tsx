"use client";

import Link from "next/link";
import { FormEvent, useMemo, useState } from "react";
import { useParams } from "next/navigation";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import {
  ENROLLMENT_STATUS_LABELS,
  ENROLLMENT_STATUSES,
  type ClassItem,
  type EnrollmentItem,
  type EnrollmentStatus,
} from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { hasStaffAccess } from "@lib/utils";
import { useAppSelector } from "@store/index";

type StudentOption = {
  id: number | string;
  fullName: string;
  email: string;
  role?: string;
};

function statusLabel(status: string) {
  return (
    ENROLLMENT_STATUS_LABELS[status as EnrollmentStatus] ?? status
  );
}

function actionsFor(status: string): Array<{
  key: string;
  label: string;
  path: string;
  variant?: "primary" | "outline" | "danger";
}> {
  switch (status) {
    case "PendingPayment":
      return [
        { key: "activate", label: "فعال‌سازی", path: "activate" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    case "Active":
      return [
        {
          key: "suspend",
          label: "تعلیق",
          path: "suspend",
          variant: "outline",
        },
        { key: "complete", label: "تکمیل", path: "complete", variant: "outline" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    case "Suspended":
      return [
        { key: "resume", label: "بازگشت به فعال", path: "resume" },
        { key: "drop", label: "انصراف", path: "drop", variant: "danger" },
      ];
    default:
      return [];
  }
}

export default function ClassEnrollmentsPage() {
  const params = useParams();
  const classId = String(params.classId ?? "");
  const role = useAppSelector((s) => s.auth.role);
  const canMutate = hasStaffAccess(role);
  const canView =
    canMutate || role === "Teacher";

  const [statusFilter, setStatusFilter] = useState<string>("");
  const [studentUserId, setStudentUserId] = useState("");
  const [asPendingPayment, setAsPendingPayment] = useState(false);
  const [message, setMessage] = useState("");
  const [busyId, setBusyId] = useState<string | null>(null);

  const enrollmentsUrl = statusFilter
    ? `Classes/${classId}/enrollments?status=${encodeURIComponent(statusFilter)}`
    : `Classes/${classId}/enrollments`;

  const { data: classData } = useGetData<ClassItem>({
    url: `Classes/${classId}`,
    id: classId,
    skip: !classId,
  });
  const { data: enrollmentsData, refetch, isLoading } = useGetData<
    EnrollmentItem[]
  >({
    url: enrollmentsUrl,
    id: `${classId}-${statusFilter || "all"}`,
    skip: !classId || !canView,
  });
  const { data: allEnrollmentsData, refetch: refetchAll } = useGetData<EnrollmentItem[]>({
    url: `Classes/${classId}/enrollments`,
    id: `${classId}-all-ids`,
    skip: !classId || !canMutate,
  });
  const { data: studentsData } = useGetData<StudentOption[]>({
    url: "Users?role=Student",
    id: "students",
    skip: !canMutate,
  });
  const [cud, { isLoading: saving }] = useCUDDataMutation();

  const cls = classData?.data;
  const enrollments = Array.isArray(enrollmentsData?.data)
    ? enrollmentsData.data
    : [];
  const students = useMemo(() => {
    const list = Array.isArray(studentsData?.data) ? studentsData.data : [];
    return list.filter((s) => (s.role ?? "Student") === "Student");
  }, [studentsData]);

  const enrolledStudentIds = useMemo(() => {
    const source = Array.isArray(allEnrollmentsData?.data)
      ? allEnrollmentsData.data
      : enrollments;
    return new Set(source.map((e) => Number(e.studentUserId)));
  }, [allEnrollmentsData, enrollments]);
  const availableStudents = students.filter(
    (s) => !enrolledStudentIds.has(Number(s.id))
  );

  async function onEnroll(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    if (!studentUserId) {
      setMessage("دانش‌آموز را انتخاب کنید");
      return;
    }
    const result = await cud({
      url: `Classes/${classId}/enroll`,
      method: "POST",
      body: {
        studentUserId: Number(studentUserId),
        asPendingPayment,
      },
      id: classId,
    });
    if ("data" in result && result.data?.isSuccess) {
      setStudentUserId("");
      setAsPendingPayment(false);
      setMessage("ثبت‌نام ذخیره شد");
      await refetch();
      await refetchAll();
    } else {
      const err = "data" in result ? result.data?.error : null;
      setMessage(err || "ثبت‌نام ناموفق بود");
    }
  }

  async function runAction(enrollmentId: number, path: string) {
    setMessage("");
    setBusyId(`${enrollmentId}-${path}`);
    try {
      const result = await cud({
        url: `Classes/enrollments/${enrollmentId}/${path}`,
        method: "POST",
        body: {},
        id: classId,
      });
      if ("data" in result && result.data?.isSuccess) {
        await refetch();
        await refetchAll();
      } else {
        const err = "data" in result ? result.data?.error : null;
        setMessage(err || "تغییر وضعیت ناموفق بود");
      }
    } finally {
      setBusyId(null);
    }
  }

  if (!canView) {
    return (
      <DashboardLayout title="ثبت‌نام کلاس">
        <p className="text-sm text-[var(--color-ink-muted)]">
          دسترسی به این صفحه ندارید.
        </p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="ثبت‌نام کلاس">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="font-medium text-[var(--color-ink)]">
            {cls?.title ?? `کلاس #${classId}`}
          </p>
          <p className="text-sm text-[var(--color-ink-muted)]">
            {cls?.level ? `${cls.level} · ` : ""}
            فعال: {cls?.enrollmentCount ?? cls?.studentCount ?? "—"}
            {cls?.capacity != null ? ` / ${cls.capacity}` : ""}
            {cls?.termName ? ` · ${cls.termName}` : ""}
          </p>
        </div>
        <Link href="/dashboard/classes">
          <Button size="sm" variant="outline">
            بازگشت به کلاس‌ها
          </Button>
        </Link>
      </div>

      {canMutate ? (
        <form
          onSubmit={onEnroll}
          className="mb-6 grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-[1fr_auto_auto]"
        >
          <label className="flex w-full flex-col gap-1.5 text-sm">
            <span className="font-medium text-[var(--color-ink)]">دانش‌آموز</span>
            <select
              className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
              value={studentUserId}
              onChange={(e) => setStudentUserId(e.target.value)}
              required
            >
              <option value="">انتخاب کنید</option>
              {availableStudents.map((s) => (
                <option key={String(s.id)} value={String(s.id)}>
                  {s.fullName} ({s.email})
                </option>
              ))}
            </select>
          </label>
          <label className="flex items-end gap-2 pb-2 text-sm">
            <input
              type="checkbox"
              checked={asPendingPayment}
              onChange={(e) => setAsPendingPayment(e.target.checked)}
            />
            <span>ابتدا PendingPayment</span>
          </label>
          <div className="flex items-end">
            <Button type="submit" disabled={saving || !studentUserId}>
              ثبت‌نام
            </Button>
          </div>
        </form>
      ) : null}

      <div className="mb-4 flex flex-wrap items-center gap-3">
        <label className="flex items-center gap-2 text-sm">
          <span className="font-medium text-[var(--color-ink)]">فیلتر وضعیت</span>
          <select
            className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
          >
            <option value="">همه</option>
            {ENROLLMENT_STATUSES.map((s) => (
              <option key={s} value={s}>
                {statusLabel(s)}
              </option>
            ))}
          </select>
        </label>
      </div>

      {message ? (
        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}

      {isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : enrollments.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          ثبت‌نامی با این فیلتر نیست.
        </p>
      ) : (
        <div className="space-y-2">
          {enrollments.map((row) => (
            <div
              key={row.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <div>
                <p className="font-medium">{row.studentName}</p>
                <p className="text-sm text-[var(--color-ink-muted)]">
                  {row.studentEmail} · {statusLabel(row.status)}
                  {row.notes ? ` · ${row.notes}` : ""}
                </p>
              </div>
              {canMutate ? (
                <div className="flex flex-wrap gap-2">
                  {actionsFor(row.status).map((action) => (
                    <Button
                      key={action.key}
                      size="sm"
                      variant={action.variant ?? "primary"}
                      disabled={busyId === `${row.id}-${action.path}`}
                      onClick={() => void runAction(row.id, action.path)}
                    >
                      {action.label}
                    </Button>
                  ))}
                </div>
              ) : null}
            </div>
          ))}
        </div>
      )}
    </DashboardLayout>
  );
}
