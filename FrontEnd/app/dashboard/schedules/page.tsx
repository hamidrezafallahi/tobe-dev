"use client";

import { FormEvent, useMemo, useState } from "react";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem } from "@models/index";
import { hasStaffAccess } from "@lib/utils";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type ApiSchedule = {
  id: number;
  classId: number;
  dayOfWeek: number | string;
  startTime: string;
  endTime: string;
  roomOrOnlineNote?: string | null;
};

const DAY_LABELS = [
  "یکشنبه",
  "دوشنبه",
  "سه‌شنبه",
  "چهارشنبه",
  "پنجشنبه",
  "جمعه",
  "شنبه",
];

function dayLabel(value: number | string) {
  if (typeof value === "number" && value >= 0 && value <= 6) return DAY_LABELS[value];
  const named: Record<string, string> = {
    Sunday: DAY_LABELS[0],
    Monday: DAY_LABELS[1],
    Tuesday: DAY_LABELS[2],
    Wednesday: DAY_LABELS[3],
    Thursday: DAY_LABELS[4],
    Friday: DAY_LABELS[5],
    Saturday: DAY_LABELS[6],
  };
  return named[String(value)] ?? String(value);
}

function extractError(err: unknown): string {
  if (err && typeof err === "object" && "data" in err) {
    const data = (err as { data?: { error?: string } }).data;
    if (data?.error) return data.error;
  }
  return "ذخیره برنامه ناموفق بود.";
}

export default function DashboardSchedulesPage() {
  const role = useAppSelector((s) => s.auth.role);
  const canSave = role === "Teacher" || hasStaffAccess(role);

  const { data: schedData, refetch } = useGetData<ApiSchedule[]>({
    url: "Schedules",
  });
  const { data: classData } = useGetData<ClassItem[]>({
    url: "Classes",
    skip: !canSave,
  });
  const [cud, { isLoading }] = useCUDDataMutation();

  const items = Array.isArray(schedData?.data) ? schedData.data : [];
  const classes = Array.isArray(classData?.data) ? classData.data : [];
  const titles = useMemo(() => {
    const map = new Map<number, string>();
    for (const cls of classes) {
      map.set(Number(cls.id), cls.title);
    }
    return map;
  }, [classes]);

  const [classId, setClassId] = useState("");
  const [dayOfWeek, setDayOfWeek] = useState("1");
  const [startTime, setStartTime] = useState("10:00");
  const [endTime, setEndTime] = useState("11:30");
  const [message, setMessage] = useState("");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    if (!canSave) return;
    setMessage("");
    try {
      const res = await cud({
        url: "Schedules",
        method: "POST",
        body: {
          classId: Number(classId),
          dayOfWeek: Number(dayOfWeek),
          startTime: `${startTime}:00`,
          endTime: `${endTime}:00`,
        },
      }).unwrap();
      if (res.isSuccess) {
        setMessage("برنامه ذخیره شد.");
        await refetch();
        return;
      }
      setMessage(res.error || "ذخیره برنامه ناموفق بود.");
    } catch (err) {
      setMessage(extractError(err));
    }
  }

  return (
    <DashboardLayout title="برنامه زمانی">
      <p className="mb-4 text-sm text-[var(--color-ink-muted)]">
        ذخیرهٔ جلسهٔ هفتگی. اگر مدرس در همان روز/ساعت کلاس دیگری داشته باشد،
        هشدار تداخل نمایش داده می‌شود و ذخیره انجام نمی‌شود.
      </p>

      {canSave ? (
        <form
          onSubmit={onSubmit}
          className="mb-6 grid grid-cols-1 gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 sm:grid-cols-2 lg:grid-cols-5"
        >
          <label className="text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">کلاس</span>
            <select
              className="box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={classId}
              onChange={(e) => setClassId(e.target.value)}
              required
            >
              <option value="">انتخاب…</option>
              {classes.map((cls) => (
                <option key={cls.id} value={cls.id}>
                  {cls.title}
                </option>
              ))}
            </select>
          </label>
          <label className="text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">روز</span>
            <select
              className="box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={dayOfWeek}
              onChange={(e) => setDayOfWeek(e.target.value)}
            >
              {DAY_LABELS.map((label, i) => (
                <option key={label} value={i}>
                  {label}
                </option>
              ))}
            </select>
          </label>
          <label className="text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">شروع</span>
            <input
              type="time"
              className="box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={startTime}
              onChange={(e) => setStartTime(e.target.value)}
              required
            />
          </label>
          <label className="text-sm">
            <span className="mb-1 block text-[var(--color-ink-muted)]">پایان</span>
            <input
              type="time"
              className="box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
              value={endTime}
              onChange={(e) => setEndTime(e.target.value)}
              required
            />
          </label>
          <div className="flex items-end">
            <Button type="submit" className="w-full" disabled={isLoading}>
              ثبت
            </Button>
          </div>
        </form>
      ) : null}

      {message ? (
        <p className="mb-4 text-sm text-[var(--color-navy)]">{message}</p>
      ) : null}

      <div className="rounded-2xl border border-[var(--color-border)] bg-white px-4">
        {items.length === 0 ? (
          <p className="py-6 text-sm text-[var(--color-ink-muted)]">
            برنامه‌ای موجود نیست.
          </p>
        ) : (
          items.map((item) => (
            <div
              key={item.id}
              className="grid gap-2 border-b border-[var(--color-border)] py-4 last:border-b-0 md:grid-cols-[1.4fr_1fr_1fr] md:items-center"
            >
              <p className="font-medium text-[var(--color-ink)]">
                {titles.get(Number(item.classId)) ?? `کلاس ${item.classId}`}
              </p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {dayLabel(item.dayOfWeek)}
              </p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {String(item.startTime).slice(0, 5)} –{" "}
                {String(item.endTime).slice(0, 5)}
                {item.roomOrOnlineNote ? ` · ${item.roomOrOnlineNote}` : ""}
              </p>
            </div>
          ))
        )}
      </div>
    </DashboardLayout>
  );
}
