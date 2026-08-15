"use client";

import ScheduleRow from "@components/molecules/ScheduleRow";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import type { ScheduleItem } from "@models/index";
import { useGetData } from "@services/apiService";

const fallback: ScheduleItem[] = [
  {
    id: "1",
    classId: "c1",
    classTitle: "انگلیسی عمومی — سطح B1",
    teacherName: "مدرس نمونه",
    startAt: new Date().toISOString(),
    endAt: new Date(Date.now() + 90 * 60 * 1000).toISOString(),
    room: "کلاس آنلاین",
  },
];

export default function SchedulePage() {
  const { t } = useI18n();
  const { data, isError, isLoading } = useGetData<ScheduleItem[]>({
    url: "Schedules",
  });
  const items =
    Array.isArray(data?.data) && data.data.length > 0 ? data.data : fallback;

  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-10">
        <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
          {t("public.scheduleTitle")}
        </h1>
        <p className="mb-6 text-sm text-[var(--color-ink-muted)]">
          {t("public.scheduleSub")}
          {isLoading ? ` · ${t("public.loading")}` : ""}
          {isError ? ` · ${t("public.sampleFallback")}` : ""}
        </p>
        <div className="rounded-2xl border border-[var(--color-border)] bg-white px-4">
          {items.map((item) => (
            <ScheduleRow key={item.id} item={item} />
          ))}
        </div>
      </div>
    </PublicLayout>
  );
}
