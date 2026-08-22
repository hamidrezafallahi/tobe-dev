"use client";

import Link from "next/link";
import { Suspense, useState } from "react";

import Button from "@components/atoms/Button";
import ClassForm from "@components/organisms/ClassForm";
import ClassEditForm from "@components/organisms/ClassEditForm";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem } from "@models/index";
import { formatRoomOccupancyFa, isRoomFull } from "@lib/roomCapacity";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type LiveSession = {
  id: number;
  classId: number;
  classTitle: string;
  status: string;
  roomCode?: string;
  activeParticipantCount?: number;
  maxParticipants?: number;
  ActiveParticipantCount?: number;
  MaxParticipants?: number;
};

function liveOccupancy(s: LiveSession): { count: number; max: number; label: string; full: boolean } {
  const count = Number(
    s.activeParticipantCount ?? s.ActiveParticipantCount ?? 0
  );
  const max = Number(s.maxParticipants ?? s.MaxParticipants ?? 10) || 10;
  return {
    count,
    max,
    label: formatRoomOccupancyFa(count, max),
    full: isRoomFull(count, max),
  };
}

export default function DashboardClassesPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canManage = role === "Teacher" || hasStaffAccess(role);
  const canCreateClass = hasStaffAccess(role);
  const { data, refetch } = useGetData<ClassItem[]>({ url: "Classes" });
  const { data: liveData, refetch: refetchLive } = useGetData<LiveSession[]>({
    url: "LiveSessions/active",
  });
  const [cud] = useCUDDataMutation();
  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [editingId, setEditingId] = useState<string | null>(null);

  const classes = Array.isArray(data?.data) ? data.data : [];
  const lives = Array.isArray(liveData?.data) ? liveData.data : [];

  function sessionHref(session: LiveSession | Record<string, unknown>) {
    const id =
      (session as LiveSession).id ??
      (session as { Id?: number }).Id;
    return id != null && Number.isFinite(Number(id))
      ? `/classroom/${Number(id)}`
      : null;
  }

  async function openSession(classId: string | number) {
    setError("");
    setBusyId(String(classId));
    try {
      const existing = lives.find(
        (s) => String(s.classId) === String(classId)
      );
      if (existing) {
        const href = sessionHref(existing);
        if (href) {
          window.location.href = href;
          return;
        }
      }

      // P079 — open only with Occurrence; prefer today's slot, else send to calendar.
      const from = new Date();
      from.setUTCHours(0, 0, 0, 0);
      const to = new Date(from);
      to.setUTCDate(to.getUTCDate() + 1);
      const occRes = await cud({
        url: `Occurrences?classId=${Number(classId)}&fromUtc=${encodeURIComponent(from.toISOString())}&toUtc=${encodeURIComponent(to.toISOString())}`,
        method: "GET",
      }).unwrap();
      const occList = Array.isArray(occRes.data) ? (occRes.data as { id?: number; Id?: number }[]) : [];
      const occurrenceId = Number(occList[0]?.id ?? occList[0]?.Id);
      if (!Number.isFinite(occurrenceId) || occurrenceId <= 0) {
        setError("برای باز کردن جلسه ابتدا از تقویم یک Occurrence امروز انتخاب کنید.");
        return;
      }

      const res = await cud({
        url: "LiveSessions/open",
        method: "POST",
        body: { classId: Number(classId), occurrenceId },
      }).unwrap();

      if (!res.isSuccess || !res.data) {
        // Session already open → refresh list and join it
        const refreshed = await refetchLive();
        const list = Array.isArray(refreshed.data?.data)
          ? (refreshed.data.data as LiveSession[])
          : [];
        const open = list.find((s) => String(s.classId) === String(classId));
        const href = open ? sessionHref(open) : null;
        if (href) {
          window.location.href = href;
          return;
        }
        setError(res.error || "باز کردن جلسه ناموفق بود");
        return;
      }

      const href = sessionHref(res.data as LiveSession);
      if (!href) {
        setError("پاسخ سرور شناسه جلسه نداشت");
        return;
      }
      await refetchLive();
      window.location.href = href;
    } catch {
      setError("خطا در باز کردن جلسه");
    } finally {
      setBusyId(null);
    }
  }

  async function closeSession(sessionId: number) {
    setBusyId(`close-${sessionId}`);
    try {
      await cud({
        url: `LiveSessions/${sessionId}/close`,
        method: "POST",
        body: {},
      }).unwrap();
      await refetchLive();
    } finally {
      setBusyId(null);
    }
  }

  async function deleteClass(classId: string) {
    if (!window.confirm("این کلاس حذف شود؟")) return;
    setError("");
    setBusyId(`delete-${classId}`);
    try {
      const result = await cud({
        url: `Classes/${classId}`,
        method: "DELETE",
        id: "All",
      }).unwrap();
      if (!result.isSuccess) {
        setError(result.error || "حذف کلاس ناموفق بود");
        return;
      }
      await refetch();
    } catch {
      setError("حذف کلاس ناموفق بود");
    } finally {
      setBusyId(null);
    }
  }

  return (
    <DashboardLayout title="کلاس‌ها">
      {canCreateClass ? (
        <div className="mb-6 w-full min-w-0 max-w-full overflow-x-hidden">
          <Suspense fallback={<p className="text-sm text-[var(--color-ink-muted)]">فرم کلاس…</p>}>
            <ClassForm onSaved={() => refetch()} />
          </Suspense>
        </div>
      ) : null}

      {error ? (
        <p className="mb-3 text-sm text-[var(--color-danger)]">{error}</p>
      ) : null}

      {lives.length > 0 ? (
        <div className="mb-6 space-y-2">
          <h2 className="text-sm font-semibold text-[var(--color-navy)]">
            جلسات باز
          </h2>
          {lives.map((s) => {
            const occ = liveOccupancy(s);
            return (
            <div
              key={s.id}
              className="flex flex-col gap-3 rounded-xl border border-teal-200 bg-teal-50 p-4 sm:flex-row sm:items-center sm:justify-between"
            >
              <div className="min-w-0">
                <p className="font-medium break-words">{s.classTitle}</p>
                <p className="text-xs text-[var(--color-ink-muted)]">
                  کد اتاق: {s.roomCode || "—"}
                  {" · "}
                  <span
                    className={
                      occ.full
                        ? "font-medium text-amber-800"
                        : undefined
                    }
                  >
                    {occ.label}
                    {occ.full ? "" : " نفر"}
                  </span>
                </p>
              </div>
              <div className="flex flex-wrap gap-2">
                {sessionHref(s) ? (
                  <Link href={sessionHref(s)!}>
                    <Button size="sm">
                      {occ.full ? "مشاهده (پر)" : "ورود به کلاس"}
                    </Button>
                  </Link>
                ) : null}
                {canManage ? (
                  <Button
                    size="sm"
                    variant="danger"
                    disabled={busyId === `close-${s.id}`}
                    onClick={() => void closeSession(s.id)}
                  >
                    بستن
                  </Button>
                ) : null}
              </div>
            </div>
            );
          })}
        </div>
      ) : null}

      <div className="space-y-2">
        {classes.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            هنوز کلاسی ثبت نشده یا API در دسترس نیست.
          </p>
        ) : (
          classes.map((cls) => {
            const live = lives.find((s) => String(s.classId) === String(cls.id));
            return (
              <div
                key={cls.id}
                className="flex flex-col gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:flex-row sm:items-start sm:justify-between"
              >
                <div className="min-w-0">
                  <p className="font-medium break-words">{cls.title}</p>
                  <p className="text-sm text-[var(--color-ink-muted)] break-words">
                    {cls.level} · {cls.teacherName}
                    {cls.enrollmentCount != null || cls.studentCount != null
                      ? ` · ${cls.enrollmentCount ?? cls.studentCount} نفر`
                      : ""}
                    {cls.termName ? ` · ${cls.termName}` : ""}
                    {cls.courseName ? ` · ${cls.courseName}` : ""}
                  </p>
                </div>
                <div className="flex w-full flex-wrap gap-2 sm:w-auto sm:max-w-[min(100%,28rem)] sm:justify-end">
                  {canCreateClass ? (
                    <>
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={() => setEditingId(editingId === String(cls.id) ? null : String(cls.id))}
                      >
                        {editingId === String(cls.id) ? "بستن ویرایش" : "ویرایش"}
                      </Button>
                      <Button
                        size="sm"
                        variant="danger"
                        disabled={busyId === `delete-${cls.id}`}
                        onClick={() => void deleteClass(String(cls.id))}
                      >
                        حذف
                      </Button>
                    </>
                  ) : null}
                  {canCreateClass || role === "Teacher" ? (
                    <>
                      <Link href={`/dashboard/classes/${cls.id}/enrollments`}>
                        <Button size="sm" variant="outline">
                          ثبت‌نام‌ها
                        </Button>
                      </Link>
                      <Link href={`/dashboard/classes/${cls.id}/modules`}>
                        <Button size="sm" variant="outline">
                          ماژول‌ها
                        </Button>
                      </Link>
                      <Link href={`/dashboard/classes/${cls.id}/assignments`}>
                        <Button size="sm" variant="outline">
                          تکالیف
                        </Button>
                      </Link>
                      <Link href={`/dashboard/classes/${cls.id}/quizzes`}>
                        <Button size="sm" variant="outline">
                          آزمون‌ها
                        </Button>
                      </Link>
                      <Link href={`/dashboard/classes/${cls.id}/gradebook`}>
                        <Button size="sm" variant="outline">
                          کارنامه
                        </Button>
                      </Link>
                      {canCreateClass ? (
                        <Link href={`/dashboard/fees?classId=${cls.id}`}>
                          <Button size="sm" variant="outline">
                            شهریه
                          </Button>
                        </Link>
                      ) : null}
                    </>
                  ) : null}
                  {canCreateClass ? (
                    <Link
                      href={`/dashboard/classes/${cls.id}/attendance-report`}
                    >
                      <Button size="sm" variant="outline">
                        گزارش حضور
                      </Button>
                    </Link>
                  ) : null}
                  {live && sessionHref(live) ? (
                    <Link href={sessionHref(live)!}>
                      <Button size="sm">ورود زنده</Button>
                    </Link>
                  ) : canManage ? (
                    <Button
                      size="sm"
                      disabled={busyId === String(cls.id)}
                      onClick={() => void openSession(cls.id)}
                    >
                      شروع کلاس آنلاین
                    </Button>
                  ) : (
                    <span className="text-xs text-[var(--color-ink-muted)]">
                      جلسه‌ای باز نیست
                    </span>
                  )}
                </div>
                {editingId === String(cls.id) ? (
                  <ClassEditForm
                    item={cls}
                    onSaved={() => {
                      setEditingId(null);
                      void refetch();
                    }}
                    onCancel={() => setEditingId(null)}
                  />
                ) : null}
              </div>
            );
          })
        )}
      </div>
    </DashboardLayout>
  );
}
