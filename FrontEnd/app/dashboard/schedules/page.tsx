"use client";

import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import ScheduleRow from "@components/molecules/ScheduleRow";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ScheduleItem } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

export default function DashboardSchedulesPage() {
  const { data, refetch } = useGetData<ScheduleItem[]>({ url: "Schedules" });
  const [cud, { isLoading }] = useCUDDataMutation();
  const items = Array.isArray(data?.data) ? data.data : [];
  const [classTitle, setClassTitle] = useState("");
  const [teacherName, setTeacherName] = useState("");
  const [startAt, setStartAt] = useState("");

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    await cud({
      url: "Schedules",
      method: "POST",
      body: {
        classTitle,
        teacherName,
        startAt,
        endAt: startAt,
      },
    });
    setClassTitle("");
    setTeacherName("");
    setStartAt("");
    refetch();
  }

  return (
    <DashboardLayout title="برنامه زمانی">
      <form
        onSubmit={onSubmit}
        className="mb-6 grid gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4 md:grid-cols-4"
      >
        <Input
          label="عنوان کلاس"
          value={classTitle}
          onChange={(e) => setClassTitle(e.target.value)}
          required
        />
        <Input
          label="مدرس"
          value={teacherName}
          onChange={(e) => setTeacherName(e.target.value)}
          required
        />
        <Input
          label="شروع"
          type="datetime-local"
          value={startAt}
          onChange={(e) => setStartAt(e.target.value)}
          required
        />
        <div className="flex items-end">
          <Button type="submit" className="w-full" disabled={isLoading}>
            ثبت
          </Button>
        </div>
      </form>
      <div className="rounded-2xl border border-[var(--color-border)] bg-white px-4">
        {items.length === 0 ? (
          <p className="py-6 text-sm text-[var(--color-ink-muted)]">
            برنامه‌ای موجود نیست.
          </p>
        ) : (
          items.map((item) => <ScheduleRow key={item.id} item={item} />)
        )}
      </div>
    </DashboardLayout>
  );
}
