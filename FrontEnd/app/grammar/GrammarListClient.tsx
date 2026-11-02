"use client";

import Link from "next/link";
import { useMemo, useState } from "react";

import { Chips, Empty, Icon, Lvl, Pill, SearchBox } from "@components/ui/kit";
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

export default function GrammarListClient({ lessons }: { lessons: GrammarListItem[] }) {
  const { t } = useI18n();
  const [f, setF] = useState<Band>("all");
  const [q, setQ] = useState("");
  const counts = useMemo(() => {
    const c: Record<Band, number> = { all: lessons.length, A: 0, B1: 0, B2: 0, C: 0 };
    lessons.forEach((l) => {
      const b = band(l.level);
      if (b !== "all") c[b]++;
    });
    return c;
  }, [lessons]);
  const term = q.trim().toLowerCase();
  const list = lessons.filter((l) => (f === "all" || band(l.level) === f) && (!term || `${l.title} ${l.summary}`.toLowerCase().includes(term)));

  return (
    <section className="sect s">
      <div className="wrap col gap-l">
        <div className="row between wrap-r gap-m">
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
          <SearchBox value={q} onChange={setQ} placeholder={t("grammarPage.search")} className="grow" />
        </div>
        {list.length === 0 ? (
          <Empty icon="note" title={t("grammarPage.emptyT")} text={t("grammarPage.emptyS")} />
        ) : (
          <div className="g" style={{ ["--c" as string]: 3, ["--ct" as string]: 2, ["--cm" as string]: 1 }}>
            {list.map((l) => (
              <Link key={l.id} className="card hov col gap-m" href={`/grammar/${l.slug}`}>
                <div className="row between">
                  <Lvl level={l.level} />
                  <span className="row gap-s xs mut">
                    <Icon name="clock" size="s" />
                    {t("grammarPage.minutes", { count: l.readMinutes })}
                    {l.hasPdf ? <Pill tone="out">PDF</Pill> : null}
                    {l.practiceCount ? <Pill tone="teal">{t("grammarPage.practice")}</Pill> : null}
                  </span>
                </div>
                <div className="col" style={{ gap: 2 }}>
                  <b className="lat" style={{ fontSize: 19 }}>
                    {l.title}
                  </b>
                  <span className="sm mut">{l.summary}</span>
                </div>
              </Link>
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
