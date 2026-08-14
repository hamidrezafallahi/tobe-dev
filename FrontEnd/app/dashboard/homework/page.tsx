"use client";

import Link from "next/link";

import Button from "@components/atoms/Button";
import DashboardLayout from "@components/templates/DashboardLayout";
import type { HomeworkInbox, HomeworkInboxItem } from "@models/index";
import { submissionStatusLabel, submissionTypeLabel } from "@models/index";
import { formatDateFa } from "@lib/utils";
import { useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

function HomeworkList({
  items,
  empty,
}: {
  items: HomeworkInboxItem[];
  empty: string;
}) {
  if (items.length === 0) {
    return <p className="text-sm text-[var(--color-ink-muted)]">{empty}</p>;
  }

  return (
    <div className="space-y-3">
      {items.map((item) => (
        <article
          key={item.id}
          className="flex flex-wrap items-start justify-between gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
        >
          <div>
            <p className="font-medium">{item.title}</p>
            <p className="mt-1 text-sm text-[var(--color-ink-muted)]">
              {item.classTitle} · مهلت {formatDateFa(item.dueAtUtc)} · نمره{" "}
              {item.maxScore} · {submissionTypeLabel(item.submissionType)}
              {item.allowLate ? " · تأخیر مجاز" : ""}
            </p>
            <p className="mt-1 text-sm text-[var(--color-ink)]">
              وضعیت:{" "}
              {item.submissionStatus == null
                ? "تحویل نشده"
                : submissionStatusLabel(item.submissionStatus)}
              {item.score != null ? ` · نمره ${item.score}` : ""}
            </p>
          </div>
          <Link href={`/dashboard/classes/${item.classId}/assignments`}>
            <Button size="sm" variant="outline">
              مشاهده / تحویل
            </Button>
          </Link>
        </article>
      ))}
    </div>
  );
}

export default function HomeworkInboxPage() {
  const role = useAppSelector((s) => s.auth.role);
  const { data, isLoading, isError } = useGetData<HomeworkInbox>({
    url: "Assignments/inbox",
    id: "homework-inbox",
    skip: role !== "Student",
  });

  const inbox = data?.data;
  const open = Array.isArray(inbox?.open) ? inbox.open : [];
  const past = Array.isArray(inbox?.past) ? inbox.past : [];

  return (
    <DashboardLayout title="صندوق تکالیف">
      {role !== "Student" ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          این صفحه فقط برای دانش‌آموز است.
        </p>
      ) : isLoading ? (
        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p className="text-sm text-[var(--color-danger)]">
          دریافت تکالیف ناموفق بود.
        </p>
      ) : (
        <div className="space-y-8">
          <section>
            <h2 className="mb-3 text-lg font-semibold text-[var(--color-ink)]">باز</h2>
            <HomeworkList items={open} empty="تکلیف بازی ندارید." />
          </section>
          <section>
            <h2 className="mb-3 text-lg font-semibold text-[var(--color-ink)]">گذشته</h2>
            <HomeworkList items={past} empty="تکلیف گذشته‌ای نیست." />
          </section>
        </div>
      )}
    </DashboardLayout>
  );
}
