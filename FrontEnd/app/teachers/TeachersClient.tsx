"use client";

import { useMemo, useState } from "react";

import TeacherCard from "@components/molecules/TeacherCard";
import PublicLayout from "@components/templates/PublicLayout";
import { useI18n } from "@lib/i18n/useI18n";
import { teachingModeKey } from "@lib/publicSite";
import { TEACHING_MODES, type PublicTeacherCard, type TeachingMode } from "@models/index";
import { useGetData } from "@services/apiService";

export default function TeachersClient() {
  const { t } = useI18n();
  const { data, isLoading, isError } = useGetData<PublicTeacherCard[]>({
    url: "Teachers",
    id: "public-teachers",
  });
  const teachers = useMemo(
    () => (data?.isSuccess && Array.isArray(data.data) ? data.data : []),
    [data]
  );
  const [language, setLanguage] = useState("");
  const [mode, setMode] = useState<TeachingMode | "">("");

  const languages = useMemo(
    () => Array.from(new Set(teachers.flatMap((tc) => tc.languages.map((l) => l.language)))).sort(),
    [teachers]
  );
  const visible = teachers.filter(
    (tc) =>
      (!language || tc.languages.some((l) => l.language === language)) &&
      (!mode || tc.teachingModes.includes(mode))
  );

  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-10">
        <header className="mb-6">
          <h1 className="mb-2 font-[family-name:var(--font-display)] text-3xl font-bold text-[var(--color-navy)]">
            {t("site.teachersTitle")}
          </h1>
          <p className="text-sm text-[var(--color-ink-muted)]">{t("site.teachersSub")}</p>
        </header>

        {teachers.length > 0 ? (
          <div className="mb-6 flex flex-wrap gap-3">
            <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
              <span className="font-medium text-[var(--color-ink)]">{t("site.language")}</span>
              <select
                value={language}
                onChange={(e) => setLanguage(e.target.value)}
                className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)]"
              >
                <option value="">{t("site.all")}</option>
                {languages.map((l) => (
                  <option key={l} value={l}>
                    {l}
                  </option>
                ))}
              </select>
            </label>
            <label className="flex min-w-[10rem] flex-col gap-1 text-sm">
              <span className="font-medium text-[var(--color-ink)]">{t("site.teachingModes")}</span>
              <select
                value={mode}
                onChange={(e) => setMode(e.target.value as TeachingMode | "")}
                className="rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)]"
              >
                <option value="">{t("site.all")}</option>
                {TEACHING_MODES.map((m) => (
                  <option key={m} value={m}>
                    {t(teachingModeKey(m))}
                  </option>
                ))}
              </select>
            </label>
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
            {teachers.length === 0 ? t("site.teachersEmpty") : t("site.notFound")}
          </p>
        ) : (
          <ul className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {visible.map((teacher) => (
              <li key={teacher.id} className="min-w-0">
                <TeacherCard teacher={teacher} />
              </li>
            ))}
          </ul>
        )}
      </div>
    </PublicLayout>
  );
}
