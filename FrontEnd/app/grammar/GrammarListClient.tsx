"use client";

import ResponsiveList from "@components/ui/ResponsiveList";
import Link from "next/link";
import { useMemo, useState } from "react";

import { Chips, Empty, Icon, Lvl, Pill, SearchBox } from "@components/ui/kit";
import ContentLanguageSelect from "@components/ui/ContentLanguageSelect";
import { ENGLISH_LANGUAGE_ID, languageName, type ContentLanguage } from "@lib/contentLanguages";
import { useI18n } from "@lib/i18n/useI18n";
import type { GrammarListItem } from "@models/redesign";

type Band = "all" | "A" | "B1" | "B2" | "C";

function band(level: string): Band {
  if (level.startsWith("A") || level.startsWith("Pre")) return "A";
  if (level.startsWith("B1")) return "B1";
  if (level.startsWith("B2")) return "B2";
  if (level.startsWith("C")) return "C";
  return "all";
}

export default function GrammarListClient({ lessons, languages }: { lessons: GrammarListItem[]; languages: ContentLanguage[] | null }) {
  const { t } = useI18n();
  const [f, setF] = useState<Band>("all");
  const [q, setQ] = useState("");
  const [languageId, setLanguageId] = useState(ENGLISH_LANGUAGE_ID);
  const languageLessons = useMemo(() => lessons.filter((l) => !languageId || (l.languageId ?? ENGLISH_LANGUAGE_ID) === languageId), [lessons, languageId]);
  const counts = useMemo(() => {
    const c: Record<Band, number> = { all: languageLessons.length, A: 0, B1: 0, B2: 0, C: 0 };
    languageLessons.forEach((l) => {
      const b = band(l.level);
      if (b !== "all") c[b]++;
    });
    return c;
  }, [languageLessons]);
  const term = q.trim().toLowerCase();
  const list = languageLessons.filter((l) => (f === "all" || band(l.level) === f) && (!term || `${l.title} ${l.summary}`.toLowerCase().includes(term)));

  return (
    <section className="py-8 sm:py-12">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
        <div className="flex items-center justify-between flex-wrap gap-4">
          <Chips<Band>
            scroll
            items={[
              { value: "all", label: t("grammarPage.all"), count: counts.all },
              { value: "A", label: "A1–A2", count: counts.A },
              { value: "B1", label: "B1", count: counts.B1 },
              { value: "B2", label: "B2", count: counts.B2 },
              ...(counts.C ? [{ value: "C" as Band, label: "C1–C2", count: counts.C }] : []),
            ]}
            value={f}
            onChange={setF}
            label={t("grammarPage.level")}
          />
          <ContentLanguageSelect value={languageId} onChange={setLanguageId} languages={languages} allowAll />
          <SearchBox value={q} onChange={setQ} placeholder={t("grammarPage.search")} className="min-w-0 flex-1" />
        </div>
        {list.length === 0 ? (
          <Empty icon="note" title={t("grammarPage.emptyT")} text={t("grammarPage.emptyS")} />
        ) : (
          <div className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3">
            <ResponsiveList resetKey={JSON.stringify([f, q, languageId])}>{list.map((l) => (
              <Link key={l.id} className="card hov flex flex-col gap-4" href={`/grammar/${l.slug}`}>
                <div className="flex items-center gap-3 justify-between">
                  <Lvl level={l.level} />
                  <span className="xs mut">{languageName(languages ?? [], l.languageId)}</span>
                  <span className="flex items-center gap-2 xs mut">
                    <Icon name="clock" size="s" />
                    {t("grammarPage.minutes", { count: l.readMinutes })}
                    {l.hasPdf ? <Pill tone="out">PDF</Pill> : null}
                    {l.practiceCount ? <Pill tone="teal">{t("grammarPage.practice")}</Pill> : null}
                  </span>
                </div>
                <div className="flex flex-col gap-3" style={{ gap: 2 }}>
                  <b className="lat" style={{ fontSize: 19 }}>
                    {l.title}
                  </b>
                  <span className="sm mut">{l.summary}</span>
                </div>
              </Link>
            ))}</ResponsiveList>
          </div>
        )}
      </div>
    </section>
  );
}
