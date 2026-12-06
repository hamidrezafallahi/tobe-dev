"use client";

import { Children, useCallback, useEffect, useRef, useState, useSyncExternalStore, type ReactNode } from "react";

import { useI18n } from "@lib/i18n/useI18n";

const PHONE = "(max-width: 639px)";
const PAGE_SIZE = 20;

function subscribe(listener: () => void) {
  const media = window.matchMedia(PHONE);
  media.addEventListener("change", listener);
  return () => media.removeEventListener("change", listener);
}

export function useListIsMobile() {
  return useSyncExternalStore(subscribe, () => window.matchMedia(PHONE).matches, () => false);
}

export function ListNavigation({
  page, pages, onPage, busy = false,
}: {
  page: number;
  pages: number;
  onPage: (page: number) => void;
  busy?: boolean;
}) {
  const { t, num } = useI18n();
  const mobile = useListIsMobile();
  const next = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    const target = next.current;
    if (!mobile || busy || page >= pages || !target || !("IntersectionObserver" in window)) return;
    const observer = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return;
      observer.disconnect();
      onPage(page + 1);
    }, { rootMargin: "0px 0px 120px" });
    observer.observe(target);
    return () => observer.disconnect();
  }, [busy, mobile, onPage, page, pages]);

  if (pages <= 1 || (mobile && page >= pages)) return null;
  const label = t("surveys.page", { page: num(page), pages: num(pages) });
  return (
    <nav className="flex items-center justify-center flex-wrap gap-3 py-2" aria-label={label} aria-busy={busy}>
      {mobile ? (
        <button ref={next} type="button" className="btn sec sm" disabled={busy} onClick={() => onPage(page + 1)}>
          {t("vocabPage.more")}
        </button>
      ) : (
        <>
          <button type="button" className="btn sec sm" disabled={busy || page <= 1} onClick={() => onPage(page - 1)}>{t("surveys.previous")}</button>
          <span className="sm mut" aria-current="page">{label}</span>
          <button type="button" className="btn sec sm" disabled={busy || page >= pages} onClick={() => onPage(page + 1)}>{t("surveys.next")}</button>
        </>
      )}
    </nav>
  );
}

export function useListWindow<T>(items: readonly T[], pageSize: number | false = PAGE_SIZE, resetKey?: string) {
  const mobile = useListIsMobile();
  const [position, setPosition] = useState({ page: 1, mobile, resetKey });
  const start = useRef<HTMLElement>(null);
  const setAnchor = useCallback((node: HTMLElement | null) => { start.current = node; }, []);
  const sameList = position.mobile === mobile && position.resetKey === resetKey;
  const pages = pageSize ? Math.max(1, Math.ceil(items.length / pageSize)) : 1;
  if (!sameList) setPosition({ page: 1, mobile, resetKey });
  const page = sameList ? Math.min(position.page, pages) : 1;
  const offset = mobile || !pageSize ? 0 : (page - 1) * pageSize;
  const visible = pageSize ? items.slice(offset, page * pageSize) : items;
  function goTo(next: number) {
    setPosition({ page: next, mobile, resetKey });
    if (!mobile) start.current?.scrollIntoView({ block: "start" });
  }
  return { visible, offset, setAnchor, controls: pages > 1 ? <ListNavigation page={page} pages={pages} onPage={goTo} /> : null };
}

/** For lists rendered by a client or server parent. The surrounding element owns their layout. */
export default function ResponsiveList({ children, resetKey, inList = false }: { children: ReactNode; resetKey?: string; inList?: boolean }) {
  const { visible, setAnchor, controls } = useListWindow(Children.toArray(children), PAGE_SIZE, resetKey);
  const Item = inList ? "li" : "div";
  return (
    <>
      {controls ? <Item ref={setAnchor} className="list-anchor" aria-hidden="true" /> : null}
      {visible}
      {controls ? <Item className="list-navigation">{controls}</Item> : null}
    </>
  );
}
