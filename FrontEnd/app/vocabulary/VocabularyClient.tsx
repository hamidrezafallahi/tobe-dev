"use client";

import { useEffect, useMemo, useRef, useState } from "react";

import { Chips, Empty, Lvl, SearchBox } from "@components/ui/kit";
import { useDebouncedValue } from "@hooks/useDebouncedValue";
import { apiGet } from "@lib/fetchJson";
import { useI18n } from "@lib/i18n/useI18n";
import { vocabularyQuery } from "@lib/vocabulary";
import type { VocabularyList, VocabularyWord } from "@models/redesign";

const LEVELS = ["A1", "A2", "B1", "B2", "C1", "C2"] as const;

export default function VocabularyClient({
  initial,
  initialQ,
  initialLevel,
}: {
  initial: VocabularyList | null;
  initialQ: string;
  initialLevel: string;
}) {
  const { t } = useI18n();
  const [q, setQ] = useState(initialQ);
  const [level, setLevel] = useState(initialLevel);
  const [words, setWords] = useState<VocabularyWord[]>(initial?.records ?? []);
  const [meta, setMeta] = useState({ total: initial?.totalCount ?? 0, page: 1, counts: initial?.levelCounts ?? [] });
  const [loading, setLoading] = useState(false);
  const [failed, setFailed] = useState(!initial);
  const term = useDebouncedValue(q.trim(), 350);
  const request = useRef(0);
  const shown = useRef(`${initialQ}|${initialLevel}`);

  async function load(page: number) {
    const id = ++request.current;
    setLoading(true);
    const res = await apiGet<VocabularyList>(`Vocabulary?${vocabularyQuery(term, level, page)}`);
    if (id !== request.current) return; // a newer search started while this one was in flight
    setLoading(false);
    setFailed(!res);
    if (!res) return;
    setWords((prev) => (page === 1 ? res.records : [...prev, ...res.records]));
    setMeta({ total: res.totalCount, page, counts: res.levelCounts });
  }

  useEffect(() => {
    const key = `${term}|${level}`;
    if (key === shown.current) return;
    shown.current = key;
    const params = new URLSearchParams();
    if (term) params.set("q", term);
    if (level) params.set("level", level);
    const qs = params.toString();
    window.history.replaceState(null, "", qs ? `?${qs}` : window.location.pathname);
    void load(1);
    // load reads term/level from this render; re-running on its identity would refetch on every render.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [term, level]);

  const chips = useMemo(() => {
    const byLevel = new Map(meta.counts.map((c) => [c.level ?? "", c.count]));
    const all = meta.counts.reduce((s, c) => s + c.count, 0);
    return [
      { value: "", label: t("vocabPage.all"), count: all },
      ...LEVELS.filter((l) => byLevel.has(l)).map((l) => ({ value: l as string, label: l, count: byLevel.get(l) })),
    ];
  }, [meta.counts, t]);

  const pending = loading || q.trim() !== term;

  return (
    <section className="py-8 sm:py-12">
      <div className="mx-auto w-full max-w-[1240px] px-4 sm:px-7 desktop:px-10 flex flex-col gap-6">
        <div className="flex items-center justify-between flex-wrap gap-4">
          <Chips<string> scroll items={chips} value={level} onChange={setLevel} label={t("vocabPage.level")} />
          <SearchBox value={q} onChange={setQ} placeholder={t("vocabPage.search")} className="min-w-0 flex-1" />
        </div>
        <p className="sm mut" aria-live="polite">
          {pending ? t("vocabPage.searching") : failed ? t("vocabPage.failed") : t("vocabPage.count", { count: meta.total })}
        </p>
        {!pending && !failed && words.length === 0 ? (
          <Empty icon="search" title={t("vocabPage.emptyT")} text={t("vocabPage.emptyS")} />
        ) : (
          <ul className="grid grid-cols-1 gap-3 sm:gap-5 sm:grid-cols-2 desktop:grid-cols-3" style={{ listStyle: "none", padding: 0, margin: 0, opacity: pending ? 0.6 : 1 }}>
            {words.map((w) => (
              <li key={w.id} className="card flex flex-col gap-2">
                <div className="flex items-center justify-between gap-2">
                  <div className="ltr flex items-center gap-2" style={{ alignItems: "baseline", flexWrap: "wrap" }}>
                    <b className="lat" lang="en" style={{ fontSize: 19 }}>
                      {w.word}
                    </b>
                    {w.ipa ? <span className="sm mut">{w.ipa}</span> : null}
                  </div>
                  <Lvl level={w.level} />
                </div>
                <span>{w.meaning}</span>
                {w.example ? (
                  <span className="sm mut ltr" lang="en">
                    {w.example}
                  </span>
                ) : null}
              </li>
            ))}
          </ul>
        )}
        {!failed && words.length < meta.total ? (
          <div className="flex items-center gap-3" style={{ justifyContent: "center" }}>
            <button type="button" className="btn sec" disabled={pending} onClick={() => void load(meta.page + 1)}>
              {t("vocabPage.more")}
            </button>
          </div>
        ) : null}
      </div>
    </section>
  );
}
