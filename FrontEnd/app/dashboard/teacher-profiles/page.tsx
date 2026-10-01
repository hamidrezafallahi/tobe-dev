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
import {
  CEFR_LEVELS,
  type TeacherLanguage,
  type TeacherProfileAdmin,
  type TeachingMode,
} from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";
import { useAppSelector } from "@store/index";

type FormState = {
  headline: string;
  bio: string;
  teachingStyle: string;
  photoUrl: string;
  yearsOfExperience: string;
  teachingModes: TeachingMode[];
  languages: TeacherLanguage[];
  isPublished: boolean;
  sortOrder: string;
};

function toForm(t: TeacherProfileAdmin): FormState {
  return {
    headline: t.headline ?? "",
    bio: t.bio ?? "",
    teachingStyle: t.teachingStyle ?? "",
    photoUrl: t.photoUrl ?? "",
    yearsOfExperience: t.yearsOfExperience != null ? String(t.yearsOfExperience) : "",
    teachingModes: t.teachingModes ?? [],
    languages: t.languages.length > 0 ? t.languages : [{ language: "", levels: [] }],
    isPublished: t.isPublished,
    sortOrder: String(t.sortOrder ?? 0),
  };
}

export default function TeacherProfilesDashboardPage() {
  const role = useAppSelector((s) => s.auth.role);
  const allowed = hasStaffAccess(role);
  const { data, isLoading, isError } = useGetData<TeacherProfileAdmin[]>({
    url: "Teachers/admin",
    id: "teacher-profiles-admin",
    skip: !allowed,
  });
  const teachers = data?.isSuccess && Array.isArray(data.data) ? data.data : [];
  const [editingUserId, setEditingUserId] = useState<number | null>(null);
  const editing = teachers.find((t) => t.userId === editingUserId) ?? null;

  if (!allowed) {
    return (
      <DashboardLayout title="صفحه اساتید">
        <p className="text-sm text-[var(--color-danger)]">این صفحه فقط برای مدیر و کارمندان مؤسسه است.</p>
      </DashboardLayout>
    );
  }

  return (
    <DashboardLayout title="صفحه اساتید">
      <div className="mb-4">
        <h1 className="font-[family-name:var(--font-display)] text-2xl font-bold text-[var(--color-navy)]">
          پروفایل عمومی اساتید
        </h1>
        <p className="text-sm text-[var(--color-ink-muted)]">
          برای هر کاربر با نقش «معلم» یک صفحه معرفی بسازید. فقط پروفایل‌های «منتشرشده» در صفحه{" "}
          <Link href="/teachers" className="text-[var(--color-teal-dark)] underline">
            اساتید
          </Link>{" "}
          نمایش داده می‌شوند. دوره‌های هر استاد به‌صورت خودکار از کلاس‌هایش خوانده می‌شود.
        </p>
      </div>

      {isLoading ? (
        <p role="status" className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>
      ) : isError ? (
        <p role="alert" className="text-sm text-[var(--color-danger)]">دریافت فهرست ناموفق بود.</p>
      ) : teachers.length === 0 ? (
        <p className="text-sm text-[var(--color-ink-muted)]">
          هیچ کاربری با نقش معلم وجود ندارد. ابتدا از بخش کاربران، معلم بسازید.
        </p>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[minmax(0,18rem)_minmax(0,1fr)]">
          <ul className="flex flex-col gap-2">
            {teachers.map((t) => (
              <li key={t.userId}>
                <button
                  type="button"
                  onClick={() => setEditingUserId(t.userId)}
                  className={`flex w-full items-center justify-between gap-2 rounded-xl border p-3 text-start text-sm transition ${
                    editingUserId === t.userId
                      ? "border-[var(--color-teal)] bg-[var(--color-teal-soft)]/40"
                      : "border-[var(--color-border)] bg-white hover:border-[var(--color-teal)]"
                  }`}
                >
                  <span className="min-w-0">
                    <span className="block truncate font-medium">{t.fullName}</span>
                    <span className="block truncate text-xs text-[var(--color-ink-muted)]" dir="ltr">
                      {t.email}
                    </span>
                  </span>
                  {t.isPublished ? (
                    <Badge>منتشرشده</Badge>
                  ) : t.profileId ? (
                    <Badge tone="amber">پیش‌نویس</Badge>
                  ) : (
                    <Badge tone="muted">بدون پروفایل</Badge>
                  )}
                </button>
              </li>
            ))}
          </ul>

          <div className="min-w-0">
            {editing ? (
              <TeacherProfileForm key={editing.userId} teacher={editing} />
            ) : (
              <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-sm text-[var(--color-ink-muted)]">
                یک استاد را از فهرست انتخاب کنید.
              </p>
            )}
          </div>
        </div>
      )}
    </DashboardLayout>
  );
}

function TeacherProfileForm({ teacher }: { teacher: TeacherProfileAdmin }) {
  const [form, setForm] = useState<FormState>(() => toForm(teacher));
  const [cud, { isLoading }] = useCUDDataMutation();
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);

  function set<K extends keyof FormState>(key: K, value: FormState[K]) {
    setForm((f) => ({ ...f, [key]: value }));
  }

  function setLanguage(index: number, next: TeacherLanguage) {
    set(
      "languages",
      form.languages.map((l, i) => (i === index ? next : l))
    );
  }

  function toggleLevel(index: number, level: string) {
    const lang = form.languages[index];
    const levels = lang.levels.includes(level)
      ? lang.levels.filter((l) => l !== level)
      : CEFR_LEVELS.filter((l) => l === level || lang.levels.includes(l));
    setLanguage(index, { ...lang, levels: [...levels] });
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage(null);
    const years = form.yearsOfExperience.trim() === "" ? null : Number(form.yearsOfExperience);
    if (years != null && (!Number.isInteger(years) || years < 0 || years > 70)) {
      setMessage({ ok: false, text: "سابقه باید عددی بین ۰ تا ۷۰ باشد." });
      return;
    }
    const result = await cud({
      url: `Teachers/admin/${teacher.userId}`,
      method: "PUT",
      body: {
        headline: form.headline.trim() || null,
        bio: form.bio.trim() || null,
        teachingStyle: form.teachingStyle.trim() || null,
        photoUrl: form.photoUrl.trim() || null,
        yearsOfExperience: years,
        teachingModes: form.teachingModes,
        languages: form.languages
          .filter((l) => l.language.trim())
          .map((l) => ({ language: l.language.trim(), levels: l.levels })),
        isPublished: form.isPublished,
        sortOrder: Number(form.sortOrder) || 0,
      },
      id: "teacher-profiles-admin",
    });
    const error = apiErrorOf(result);
    setMessage(error ? { ok: false, text: error.message || "ذخیره ناموفق بود." } : { ok: true, text: "ذخیره شد." });
  }

  return (
    <form onSubmit={onSubmit} className="flex flex-col gap-4 rounded-xl border border-[var(--color-border)] bg-white p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-semibold text-[var(--color-navy)]">{teacher.fullName}</h2>
        {teacher.profileId && teacher.isPublished ? (
          <Link href={`/teachers/${teacher.profileId}`} className="text-sm text-[var(--color-teal-dark)] underline" target="_blank">
            مشاهده صفحه عمومی
          </Link>
        ) : null}
      </div>

      <div className="grid gap-3 md:grid-cols-2">
        <Input
          name="headline"
          label="عنوان کوتاه (مثلاً مدرس IELTS)"
          value={form.headline}
          onChange={(e) => set("headline", e.target.value)}
          maxLength={200}
        />
        <Input
          name="photoUrl"
          label="آدرس عکس (https://… یا /uploads/…)"
          value={form.photoUrl}
          onChange={(e) => set("photoUrl", e.target.value)}
          dir="ltr"
          maxLength={500}
        />
        <Input
          name="yearsOfExperience"
          label="سابقه تدریس (سال)"
          value={form.yearsOfExperience}
          onChange={(e) => set("yearsOfExperience", e.target.value)}
          inputMode="numeric"
          dir="ltr"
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
        <span className="font-medium">درباره استاد</span>
        <textarea
          value={form.bio}
          onChange={(e) => set("bio", e.target.value)}
          rows={4}
          maxLength={4000}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">روش تدریس</span>
        <textarea
          value={form.teachingStyle}
          onChange={(e) => set("teachingStyle", e.target.value)}
          rows={3}
          maxLength={2000}
          className="w-full rounded-lg border border-[var(--color-border)] px-3 py-2"
        />
      </label>

      <TeachingModesPicker value={form.teachingModes} onChange={(v) => set("teachingModes", v)} />

      <fieldset className="flex flex-col gap-3 text-sm">
        <legend className="mb-1 font-medium">زبان‌ها و سطح‌ها</legend>
        {form.languages.map((lang, index) => (
          <div key={index} className="rounded-lg border border-[var(--color-border)] p-3">
            <div className="mb-2 flex flex-wrap items-end gap-2">
              <Input
                name={`language-${index}`}
                label="زبان"
                value={lang.language}
                onChange={(e) => setLanguage(index, { ...lang, language: e.target.value })}
                maxLength={60}
                className="max-w-xs"
              />
              <Button
                variant="ghost"
                size="sm"
                onClick={() =>
                  set(
                    "languages",
                    form.languages.length > 1
                      ? form.languages.filter((_, i) => i !== index)
                      : [{ language: "", levels: [] }]
                  )
                }
              >
                حذف
              </Button>
            </div>
            <div className="flex flex-wrap gap-1.5">
              {CEFR_LEVELS.map((level) => (
                <label
                  key={level}
                  className={`flex cursor-pointer items-center gap-1 rounded-md border px-2 py-1 text-xs focus-within:ring-2 focus-within:ring-[var(--color-teal)]/40 ${
                    lang.levels.includes(level)
                      ? "border-[var(--color-teal)] bg-[var(--color-teal-soft)]"
                      : "border-[var(--color-border)]"
                  }`}
                >
                  <input
                    type="checkbox"
                    checked={lang.levels.includes(level)}
                    onChange={() => toggleLevel(index, level)}
                    className="sr-only"
                  />
                  {level}
                </label>
              ))}
            </div>
          </div>
        ))}
        <div>
          <Button
            variant="outline"
            size="sm"
            onClick={() => set("languages", [...form.languages, { language: "", levels: [] }])}
          >
            افزودن زبان
          </Button>
        </div>
      </fieldset>

      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={form.isPublished} onChange={(e) => set("isPublished", e.target.checked)} />
        نمایش در سایت (منتشرشده)
      </label>

      {message ? (
        <p role={message.ok ? "status" : "alert"} className={message.ok ? "text-sm text-[var(--color-teal-dark)]" : "text-sm text-[var(--color-danger)]"}>
          {message.text}
        </p>
      ) : null}

      <div>
        <Button type="submit" disabled={isLoading}>
          {isLoading ? "در حال ذخیره…" : "ذخیره پروفایل"}
        </Button>
      </div>
    </form>
  );
}
