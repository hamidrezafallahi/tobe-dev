"use client";

import { useMemo, useState } from "react";

import { MODE_KEY, TeacherCard } from "@components/site/blocks";
import { Chips, Empty } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import type { PublicTeacherCard } from "@models/index";

export default function TeachersClient({ teachers }: { teachers: PublicTeacherCard[] }) {
  const { t } = useI18n();
  const languages = useMemo(() => [...new Set(teachers.flatMap((tc) => tc.languages.map((l) => l.language)))], [teachers]);
  const modes = useMemo(() => [...new Set(teachers.flatMap((tc) => tc.teachingModes))], [teachers]);
  const [lang, setLang] = useState("all");
  const [mode, setMode] = useState("all");

  const list = teachers.filter(
    (tc) => (lang === "all" || tc.languages.some((l) => l.language === lang)) && (mode === "all" || tc.teachingModes.includes(mode as never))
  );

  return (
    <section className="py-8 sm:py-12">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
        <div className="flex flex-col gap-2">
          {languages.length > 1 ? (
            <Chips scroll items={[{ value: "all", label: t("teachersPage.allLanguages") }, ...languages.map((l) => ({ value: l, label: l }))]} value={lang} onChange={setLang} label={t("teachersPage.language")} />
          ) : null}
          {modes.length > 0 ? (
            <Chips scroll items={[{ value: "all", label: t("teachersPage.allModes") }, ...modes.map((m) => ({ value: m, label: MODE_KEY[m] ? t(MODE_KEY[m]) : m }))]} value={mode} onChange={setMode} label={t("teachersPage.mode")} />
          ) : null}
        </div>
        {list.length === 0 ? (
          <Empty icon="users" title={t("teachersPage.emptyT")} text={t("teachersPage.emptyS")} />
        ) : (
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
            {list.map((tc) => (
              <TeacherCard key={tc.id} t={tc} />
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
