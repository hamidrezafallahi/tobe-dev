"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState, type RefObject } from "react";

import { Icon, type IconName } from "@components/ui/kit";
import { useApi } from "@lib/useApi";
import type { SearchHit } from "@models/redesign";

const KIND: Record<string, [string, IconName]> = {
  class: ["کلاس", "grid"],
  user: ["کاربر", "user"],
  invoice: ["فاکتور", "receipt"],
  "placement-request": ["درخواست تعیین سطح", "phone"],
  course: ["دوره", "layers"],
  assignment: ["تکلیف", "inbox"],
  word: ["واژه", "words"],
  grammar: ["درس گرامر", "note"],
};

/** Top-bar global search (Ctrl K) — role-scoped results from /api/Search. */
export default function SearchMenu({ inputRef }: { inputRef: RefObject<HTMLInputElement | null> }) {
  const router = useRouter();
  const [q, setQ] = useState("");
  const [term, setTerm] = useState("");
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const boxRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const t = window.setTimeout(() => setTerm(q.trim()), 250);
    return () => window.clearTimeout(t);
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
    <div className="search" ref={boxRef}>
      <label className="inpw">
        <span className="sr">جستجو</span>
        <Icon name="search" size="s" />
        <input
          ref={inputRef}
          className="inp"
          type="search"
          placeholder="جستجو در کلاس‌ها، زبان‌آموزان، فاکتورها…"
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
        <div className="srch-pop" id="search-results" role="listbox">
          {isFetching && hits.length === 0 ? <p className="sm mut" style={{ padding: 10 }}>در حال جستجو…</p> : null}
          {!isFetching && hits.length === 0 ? <p className="sm mut" style={{ padding: 10 }}>نتیجه‌ای پیدا نشد.</p> : null}
          {hits.map((h, i) => {
            const [label, icon] = KIND[h.kind] ?? [h.kind, "search"];
            return (
              <Link
                key={`${h.kind}-${h.id}`}
                href={h.url}
                className={i === active ? "on" : ""}
                role="option"
                aria-selected={i === active}
                onMouseEnter={() => setActive(i)}
                onClick={() => setOpen(false)}
              >
                <span className="ico sm navy">
                  <Icon name={icon} size="s" />
                </span>
                <span className="col grow" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>{h.title}</b>
                  <span className="xs mut" style={{ whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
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
