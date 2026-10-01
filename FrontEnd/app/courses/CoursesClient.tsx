"use client";

import { useMemo, useState } from "react";

import CourseCard from "@components/molecules/CourseCard";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { CEFR_LEVELS, type PublicCourseCard } from "@models/index";
import { useGetData } from "@services/apiService";

export default function CoursesClient() {
  const { t } = useI18n();
  const { data, isLoading, isError } = useGetData<PublicCourseCard[]>({
    url: "PublicCourses",
    id: "public-courses",
  });
  const courses = useMemo(
    () => (data?.isSuccess && Array.isArray(data.data) ? data.data : []),
    [data]
  );
  const [language, setLanguage] = useState("");
  const [level, setLevel] = useState("");

  const languages = useMemo(
    () => Array.from(new Set(courses.map((c) => c.language))).sort(),
    [courses]
  );
  const levels = useMemo(
    () => CEFR_LEVELS.filter((l) => courses.some((c) => c.levelCode === l)),
    [courses]
  );
  const visible = courses.filter(
    (c) => (!language || c.language === language) && (!level || c.levelCode === level)
  );

  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-10">
        <header className="mb-6">
          <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
            {t("site.coursesTitle")}
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">{t("site.coursesSub")}</p>
        </header>

        {courses.length > 0 ? (
          <div className="mb-6 flex flex-wrap gap-3">
            <FilterSelect
              label={t("site.language")}
              value={language}
              onChange={setLanguage}
              options={languages}
              allLabel={t("site.all")}
            />
            <FilterSelect
              label={t("site.level")}
              value={level}
              onChange={setLevel}
              options={[...levels]}
              allLabel={t("site.all")}
            />
          </div>
        ) : null}

        {isLoading ? (
          <p role="status" className="text-sm text-[var(--color-ink-muted)]">
            {t("site.loading")}
          </p>
        ) : isError ? (
          <p role="alert" className="text-sm text-[var(--color-danger)]">
            {t("site.loadError")}
          </p>
        ) : visible.length === 0 ? (
          <p className="rounded-xl border border-dashed border-[var(--color-border)] bg-white p-6 text-center text-sm text-[var(--color-ink-muted)]">
            {courses.length === 0 ? t("site.coursesEmpty") : t("site.notFound")}
          </p>
        ) : (
          <ul className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {visible.map((course) => (
              <li key={course.id} className="min-w-0">
                <CourseCard course={course} />
              </li>
            ))}
          </ul>
        )}
      </div>
    </PublicLayout>
  );
}

function FilterSelect({
  label,
  value,
  onChange,
  options,
  allLabel,
}: {
  label: string;
  value: string;
  onChange: (v: string) => void;
  options: string[];
  allLabel: string;
}) {
  return (
    <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
      <span className="font-medium text-[var(--color-ink)]">{label}</span>
      <select
        value={value}
        onChange={(e) => onChange(e.target.value)}
        className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)]"
      >
        <option value="">{allLabel}</option>
        {options.map((o) => (
          <option key={o} value={o}>
            {o}
          </option>
        ))}
      </select>
    </label>
  );
}
