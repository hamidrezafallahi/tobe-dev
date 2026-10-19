"use client";

import { useMemo, useState } from "react";

import { MODE_FA, TeacherCard } from "@components/site/blocks";
import { Chips, Empty } from "@components/ui/kit";
import type { PublicTeacherCard } from "@models/index";

export default function TeachersClient({ teachers }: { teachers: PublicTeacherCard[] }) {
  const languages = useMemo(() => [...new Set(teachers.flatMap((t) => t.languages.map((l) => l.language)))], [teachers]);
  const modes = useMemo(() => [...new Set(teachers.flatMap((t) => t.teachingModes))], [teachers]);
  const [lang, setLang] = useState("all");
  const [mode, setMode] = useState("all");

  const list = teachers.filter(
    (t) => (lang === "all" || t.languages.some((l) => l.language === lang)) && (mode === "all" || t.teachingModes.includes(mode as never))
  );

  return (
    <section className="sect s">
      <div className="wrap col gap-l">
        <div className="col gap-s">
          {languages.length > 1 ? (
            <Chips scroll items={[{ value: "all", label: "همهٔ زبان‌ها" }, ...languages.map((l) => ({ value: l, label: l }))]} value={lang} onChange={setLang} label="زبان" />
          ) : null}
          {modes.length > 0 ? (
            <Chips scroll items={[{ value: "all", label: "همهٔ شیوه‌ها" }, ...modes.map((m) => ({ value: m, label: MODE_FA[m] ?? m }))]} value={mode} onChange={setMode} label="شیوهٔ تدریس" />
          ) : null}
        </div>
        {list.length === 0 ? (
          <Empty icon="users" title="استادی با این فیلتر نیست" text="فیلتر دیگری را امتحان کنید." />
        ) : (
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {list.map((t) => (
              <TeacherCard key={t.id} t={t} />
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
