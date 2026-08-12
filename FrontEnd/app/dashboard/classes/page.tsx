"use client";

import ClassForm from "@components/organisms/ClassForm";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { ClassItem } from "@models/index";
import { useGetData } from "@services/apiService";

export default function DashboardClassesPage() {
  const { data, refetch } = useGetData<ClassItem[]>({ url: "Classes" });
  const classes = Array.isArray(data?.data) ? data.data : [];

  return (
    <DashboardLayout title="کلاس‌ها">
      <div className="mb-6">
        <ClassForm onSaved={() => refetch()} />
      </div>
      <div className="space-y-2">
        {classes.length === 0 ? (
          <p className="text-sm text-[var(--color-ink-muted)]">
            هنوز کلاسی ثبت نشده یا API در دسترس نیست.
          </p>
        ) : (
          classes.map((cls) => (
            <div
              key={cls.id}
              className="rounded-xl border border-[var(--color-border)] bg-white p-4"
            >
              <p className="font-medium">{cls.title}</p>
              <p className="text-sm text-[var(--color-ink-muted)]">
                {cls.level} · {cls.teacherName}
              </p>
            </div>
          ))
        )}
      </div>
    </DashboardLayout>
  );
}
