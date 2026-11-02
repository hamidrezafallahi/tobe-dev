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
    <section className="sect s">
      <div className="wrap col gap-l">
        <div className="col gap-s">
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
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {list.map((tc) => (
              <TeacherCard key={tc.id} t={tc} />
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
