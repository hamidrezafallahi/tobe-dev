"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState, type RefObject } from "react";

import { Icon, type IconName } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";
import { useApi } from "@lib/useApi";
import type { SearchHit } from "@models/redesign";

const KIND: Record<string, [MessageKey, IconName]> = {
  class: ["search.kind.class", "grid"],
  user: ["search.kind.user", "user"],
  invoice: ["search.kind.invoice", "receipt"],
  "placement-request": ["search.kind.placementRequest", "phone"],
  course: ["search.kind.course", "layers"],
  assignment: ["search.kind.assignment", "inbox"],
  word: ["search.kind.word", "words"],
  grammar: ["search.kind.grammar", "note"],
};

/** Top-bar global search (Ctrl K) — role-scoped results from /api/Search. */
export default function SearchMenu({ inputRef }: { inputRef: RefObject<HTMLInputElement | null> }) {
  const { t } = useI18n();
  const router = useRouter();
  const [q, setQ] = useState("");
  const [term, setTerm] = useState("");
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const boxRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const timer = window.setTimeout(() => setTerm(q.trim()), 250);
    return () => window.clearTimeout(timer);
  }, [q]);

  const { data, isFetching } = useApi<{ query: string; hits: SearchHit[] }>(
    term.length >= 2 ? `Search?q=${encodeURIComponent(term)}` : null,
    { id: `search-${term}` }
  );
  const hits = data?.hits ?? [];

  useEffect(() => setActive(0), [term]);
  useEffect(() => {
    function onDoc(e: MouseEvent) {
      if (!boxRef.current?.contains(e.target as Node)) setOpen(false);
    }
    document.addEventListener("mousedown", onDoc);
    return () => document.removeEventListener("mousedown", onDoc);
  }, []);

  function go(hit: SearchHit) {
    setOpen(false);
    setQ("");
    router.push(hit.url);
  }

  return (
    <div className="relative hidden max-w-[440px] flex-1 sm:block" ref={boxRef}>
      <label className="inpw">
        <span className="sr-only">{t("search.label")}</span>
        <Icon name="search" size="s" />
        <input
          ref={inputRef}
          className="inp h-[42px]! border-transparent! bg-(--paper)!"
          type="search"
          placeholder={t("search.placeholder")}
          value={q}
          onChange={(e) => {
            setQ(e.target.value);
            setOpen(true);
          }}
          onFocus={() => setOpen(true)}
          onKeyDown={(e) => {
            if (e.key === "ArrowDown") {
              e.preventDefault();
              setActive((a) => Math.min(a + 1, hits.length - 1));
            } else if (e.key === "ArrowUp") {
              e.preventDefault();
              setActive((a) => Math.max(a - 1, 0));
            } else if (e.key === "Enter" && hits[active]) {
              e.preventDefault();
              go(hits[active]);
            } else if (e.key === "Escape") {
              setOpen(false);
            }
          }}
          aria-expanded={open && term.length >= 2}
          aria-controls="search-results"
          role="combobox"
          aria-autocomplete="list"
        />
      </label>
      {open && term.length >= 2 ? (
        <div className="absolute inset-x-0 top-[calc(100%+6px)] z-70 max-h-[420px] overflow-auto rounded-[14px] border border-(--line) bg-(--card) p-1.5 shadow-(--sh-l)" id="search-results" role="listbox">
          {isFetching && hits.length === 0 ? <p className="sm mut" style={{ padding: 10 }}>{t("search.searching")}</p> : null}
          {!isFetching && hits.length === 0 ? <p className="sm mut" style={{ padding: 10 }}>{t("search.noResults")}</p> : null}
          {hits.map((h, i) => {
            const kind = KIND[h.kind];
            const label = kind ? t(kind[0]) : h.kind;
            const icon: IconName = kind?.[1] ?? "search";
            return (
              <Link
                key={`${h.kind}-${h.id}`}
                href={h.url}
                className="flex items-center gap-2.5 rounded-[10px] px-2.5 py-[9px] hover:bg-(--teal-0) aria-selected:bg-(--teal-0)"
                role="option"
                aria-selected={i === active}
                onMouseEnter={() => setActive(i)}
                onClick={() => setOpen(false)}
              >
                <span className="ico sm navy">
                  <Icon name={icon} size="s" />
                </span>
                <span className="flex min-w-0 flex-1 flex-col">
                  <b className="sm truncate">{h.title}</b>
                  <span className="xs mut truncate">
                    {label}
                    {h.subtitle ? ` · ${h.subtitle}` : ""}
                  </span>
                </span>
              </Link>
            );
          })}
        </div>
      ) : null}
    </div>
  );
}
