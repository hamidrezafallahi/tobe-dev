"use client";

import Link from "next/link";
import { FormEvent, useState } from "react";

import Badge from "@components/atoms/Badge";
import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import TeachingModesPicker from "@components/molecules/TeachingModesPicker";
import DashboardLayout from "@components/templates/DashboardLayout";
import { apiErrorOf } from "@lib/publicSite";
import { hasStaffAccess } from "@lib/utils";
import type { CoursePublicProfileAdmin, TeachingMode } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type FormState = {
  language: string;
  shortDescription: string;
  description: string;
  highlights: string;
  audience: string;
  imageUrl: string;
  teachingModes: TeachingMode[];
  isPublished: boolean;
  sortOrder: string;
};

function toForm(c: CoursePublicProfileAdmin): FormState {
  return {
    language: c.language ?? "",
    shortDescription: c.shortDescription ?? "",
    description: c.description ?? "",
    highlights: c.highlights ?? "",
    audience: c.audience ?? "",
    imageUrl: c.imageUrl ?? "",
    teachingModes: c.teachingModes ?? [],
    isPublished: c.isPublished,
    sortOrder: String(c.sortOrder ?? 0),
  };
}

export default function CoursePagesDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasStaffAccess(role);
  const { data, isLoading, isError } = useGetData<CoursePublicProfileAdmin[]>({
    url: "PublicCourses/admin",
    id: "course-pages-admin",
    skip: !allowed,
  });
  const courses = data?.isSuccess && Array.isArray(data.data) ? data.data : [];
  const [editingId, setEditingId] = useState<number | null>(null);
  const editing = courses.find((c) => c.courseId === editingId) ?? null;

  if (!allowed) {
    return (
      <DashboardLayout title="صفحه دوره‌ها">
        <p className="text-sm text-[var(--color-danger)]">این صفحه فقط برای مدیر و کارمندان مؤسسه است.</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="صفحه دوره‌ها">
      <div className="mb-4">
        <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
          معرفی عمومی دوره‌ها
        </h1>
        <p className="text-sm text-[var(--color-ink-muted)]">
          برای دوره‌های کاتالوگ (بخش «کاتالوگ») متن معرفی، ویژگی‌ها و نحوه برگزاری را بنویسید. فقط دوره‌های فعالِ «منتشرشده» در صفحه{" "}
          <Link href="/courses" className="text-[var(--color-teal-dark)] underline">
            دوره‌ها
          </Link>{" "}
          دیده می‌شوند. سطح، تعداد جلسات، ظرفیت، شهریه و کلاس‌های باز از اطلاعات خود دوره خوانده می‌شود.
        </p>
      </div>

      {isLoading ? (
        <p role="status" className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p role="alert" className="text-sm text-[var(--color-danger)]">دریافت فهرست ناموفق بود.</p>
      ) : courses.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هنوز دوره‌ای در{" "}
          <Link href="/dashboard/programs" className="underline">
            کاتالوگ
          </Link>{" "}
          تعریف نشده است.
        </p>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[minmax(0,18rem)_minmax(0,1fr)]">
          <ul className="flex flex-col gap-2">
            {courses.map((c) => (
              <li key={c.courseId}>
                <button
                  type="button"
                  onClick={() => setEditingId(c.courseId)}
                  className={`flex w-full items-center justify-between gap-2 rounded-xl border p-3 text-start text-sm transition ${
                    editingId === c.courseId
                      ? "border-[var(--color-teal)] bg-[var(--color-teal-soft)]/40"
                      : "border-[var(--color-border)] bg-white hover:border-[var(--color-teal)]"
                  }`}
                >
                  <span className="min-w-0">
                    <span className="block truncate font-medium">{c.courseName}</span>
                    <span className="block truncate text-xs text-[var(--color-ink-muted)]">
                      {c.programName} · {c.levelCode}
                      {c.courseIsActive ? "" : " · غیرفعال"}
                    </span>
                  </span>
                  {c.isPublished ? (
                    <Badge>منتشرشده</Badge>
                  ) : c.hasProfile ? (
                    <Badge tone="amber">پیش‌نویس</Badge>
                  ) : (
                    <Badge tone="muted">بدون معرفی</Badge>
                  )}
                </button>
              </li>
            ))}
          </ul>
          <div className="min-w-0">
            {editing ? (
              <CourseProfileForm key={editing.courseId} course={editing} />
            ) : (
              <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-sm text-[var(--color-ink-muted)]">
                یک دوره را از فهرست انتخاب کنید.
              </p>
            )}
          </div>
        </div>
      )}
    </DashboardLayout>
  );
}

function CourseProfileForm({ course }: { course: CoursePublicProfileAdmin }) {
  const [form, setForm] = useState<FormState>(() => toForm(course));
  const [cud, { isLoading }] = useCUDDataMutation();
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  function set<K extends keyof FormState>(key: K, value: FormState[K]) {
    setForm((f) => ({ ...f, [key]: value }));
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage(null);
    if (!form.language.trim()) {
      setMessage({ ok: false, text: "زبان دوره الزامی است." });
      return;
    }
    const result = await cud({
      url: `PublicCourses/${course.courseId}/profile`,
      method: "PUT",
      body: {
        language: form.language.trim(),
        shortDescription: form.shortDescription.trim() || null,
        description: form.description.trim() || null,
        highlights: form.highlights.trim() || null,
        audience: form.audience.trim() || null,
        imageUrl: form.imageUrl.trim() || null,
        teachingModes: form.teachingModes,
        isPublished: form.isPublished,
        sortOrder: Number(form.sortOrder) || 0,
      },
      id: "course-pages-admin",
    });
    const error = apiErrorOf(result);
    setMessage(error ? { ok: false, text: error.message || "ذخیره ناموفق بود." } : { ok: true, text: "ذخیره شد." });
  }

  return (
    <form onSubmit={onSubmit} className="flex flex-col gap-4 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-semibold text-[var(--color-navy)]">
          {course.courseName} <span className="text-sm font-normal text-[var(--color-ink-muted)]">({course.levelCode})</span>
        </h2>
        {course.isPublished && course.courseIsActive ? (
          <Link href={`/courses/${course.courseId}`} className="text-sm text-[var(--color-teal-dark)] underline" target="_blank">
            مشاهده صفحه عمومی
          </Link>
        ) : null}
      </div>

      <div className="grid gap-3 md:grid-cols-2">
        <Input
          name="language"
          label="زبان (مثلاً انگلیسی)"
          value={form.language}
          onChange={(e) => set("language", e.target.value)}
          maxLength={60}
          required
        />
        <Input
          name="imageUrl"
          label="آدرس تصویر (اختیاری)"
          value={form.imageUrl}
          onChange={(e) => set("imageUrl", e.target.value)}
          dir="ltr"
          maxLength={500}
        />
        <Input
          name="sortOrder"
          label="ترتیب نمایش (کوچک‌تر = بالاتر)"
          value={form.sortOrder}
          onChange={(e) => set("sortOrder", e.target.value)}
          inputMode="numeric"
          dir="ltr"
        />
      </div>

      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">توضیح کوتاه (روی کارت)</span>
        <textarea
          value={form.shortDescription}
          onChange={(e) => set("shortDescription", e.target.value)}
          rows={2}
          maxLength={500}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">معرفی کامل دوره</span>
        <textarea
          value={form.description}
          onChange={(e) => set("description", e.target.value)}
          rows={6}
          maxLength={8000}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">ویژگی‌ها (هر خط یک مورد)</span>
        <textarea
          value={form.highlights}
          onChange={(e) => set("highlights", e.target.value)}
          rows={4}
          maxLength={2000}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">مناسب برای</span>
        <textarea
          value={form.audience}
          onChange={(e) => set("audience", e.target.value)}
          rows={2}
          maxLength={1000}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>

      <TeachingModesPicker value={form.teachingModes} onChange={(v) => set("teachingModes", v)} legend="نحوه برگزاری" />

      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={form.isPublished} onChange={(e) => set("isPublished", e.target.checked)} />
        نمایش در سایت (منتشرشده)
      </label>
      {!course.courseIsActive ? (
        <p className="text-xs text-amber-800">این دوره در کاتالوگ غیرفعال است و تا فعال‌سازی در سایت نمایش داده نمی‌شود.</p>
      ) : null}

      {message ? (
        <p role={message.ok ? "status" : "alert"} className={message.ok ? "text-sm text-[var(--color-teal-dark)]" : "text-sm text-[var(--color-danger)]"}>
          {message.text}
        </p>
      ) : null}

      <div>
        <Button type="submit" disabled={isLoading}>
          {isLoading ? "در حال ذخیره…" : "ذخیره"}
        </Button>
      </div>
    </form>
  );
}
