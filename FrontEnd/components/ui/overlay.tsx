"use client";

import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";

import Icon from "@components/ui/Icon";
import { useI18n } from "@lib/i18n/useI18n";

export const overlayClass = "fixed inset-0 z-60 flex";
export const scrimClass = "absolute inset-0 bg-[rgba(7,18,28,.42)]";
export const sheetClass =
  "relative mt-auto max-h-[86dvh] w-full overflow-auto rounded-t-[22px] bg-(--card) px-[18px] pt-2.5 pb-[calc(24px+env(safe-area-inset-bottom))] text-(--text) shadow-(--sh-l) before:mx-auto before:mb-3 before:block before:h-[5px] before:w-10 before:rounded-[3px] before:bg-(--line)";

function useEscape(onClose: () => void, open: boolean) {
  useEffect(() => {
    if (!open) return;
    const prev = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") onClose();
    }
    document.addEventListener("keydown", onKey);
    return () => {
      document.body.style.overflow = prev;
      document.removeEventListener("keydown", onKey);
    };
  }, [onClose, open]);
}

/** Side drawer on desktop/tablet; full-height panel on phones. */
export function Drawer({
  open,
  onClose,
  title,
  sub,
  children,
  footer,
  label,
}: {
  open: boolean;
  onClose: () => void;
  title: ReactNode;
  sub?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
  label?: string;
}) {
  const { t } = useI18n();
  useEscape(onClose, open);
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (open) ref.current?.focus();
  }, [open]);
  if (!open) return null;
  return (
    <div className={overlayClass} role="dialog" aria-modal="true" aria-label={label ?? (typeof title === "string" ? title : undefined)}>
      <div className={scrimClass} onClick={onClose} />
      <div className="relative ms-auto flex h-dvh w-full max-w-[520px] flex-col gap-[18px] overflow-auto bg-(--card) px-4 py-5 text-(--text) shadow-(--sh-l) sm:px-[26px] sm:py-6" ref={ref} tabIndex={-1}>
        <div className="flex items-start gap-3 justify-between">
          <div className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
            {sub ? <span className="xs mut">{sub}</span> : null}
            <b className="h2">{title}</b>
          </div>
          <button type="button" className="btn ghost ic" onClick={onClose} aria-label={t("common.close")}>
            <Icon name="x" />
          </button>
        </div>
        {children}
        {footer ? <div className="flex items-center gap-2" style={{ marginTop: "auto" }}>{footer}</div> : null}
      </div>
    </div>
  );
}

export function Modal({
  open,
  onClose,
  title,
  children,
  footer,
}: {
  open: boolean;
  onClose: () => void;
  title: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
}) {
  const { t } = useI18n();
  useEscape(onClose, open);
  if (!open) return null;
  return (
    <div className={overlayClass} role="dialog" aria-modal="true" aria-label={typeof title === "string" ? title : undefined}>
      <div className={scrimClass} onClick={onClose} />
      <div className="relative m-auto flex max-h-[calc(100dvh-32px)] w-[calc(100%-24px)] max-w-[520px] flex-col gap-4 overflow-auto rounded-[18px] bg-(--card) px-[18px] py-5 text-(--text) shadow-(--sh-l) sm:w-[calc(100%-32px)] sm:rounded-[20px] sm:p-[26px]">
        <div className="flex items-center gap-3 justify-between">
          <b className="h2">{title}</b>
          <button type="button" className="btn ghost ic" onClick={onClose} aria-label={t("common.close")}>
            <Icon name="x" />
          </button>
        </div>
        {children}
        {footer ? <div className="mfoot flex flex-wrap items-center gap-2 max-sm:flex-col-reverse max-sm:items-stretch">{footer}</div> : null}
      </div>
    </div>
  );
}

/** Bottom sheet (phones). `className` restyles the panel, e.g. `mnav` for the public site's side menu. */
export function Sheet({
  open,
  onClose,
  children,
  label,
  style,
  className,
}: {
  open: boolean;
  onClose: () => void;
  children: ReactNode;
  label: string;
  style?: React.CSSProperties;
  className?: string;
}) {
  useEscape(onClose, open);
  if (!open) return null;
  return (
    <div className={overlayClass} role="dialog" aria-modal="true" aria-label={label}>
      <div className={scrimClass} onClick={onClose} />
      <div className={className ? `${sheetClass} ${className}` : sheetClass} style={style}>
        {children}
      </div>
    </div>
  );
}

/* ─── Toasts ───────────────────────────────────────────────────────── */
type ToastItem = { id: number; text: string; bad?: boolean };
const ToastCtx = createContext<(text: string, bad?: boolean) => void>(() => undefined);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([]);
  const show = useCallback((text: string, bad?: boolean) => {
    const id = Date.now() + Math.random();
    setItems((prev) => [...prev.slice(-2), { id, text, bad }]);
    window.setTimeout(() => setItems((prev) => prev.filter((t) => t.id !== id)), 3800);
  }, []);
  return (
    <ToastCtx.Provider value={show}>
      {children}
      {items.map((t, i) => (
        <div
          key={t.id}
          className={`fixed start-1/2 z-80 flex max-w-[calc(100%-32px)] items-center gap-2.5 rounded-xl px-4 py-3 text-[14px] text-white shadow-(--sh-l) ltr:-translate-x-1/2 rtl:translate-x-1/2 ${t.bad ? "bg-(--bad)" : "bg-(--ink)"}`}
          role={t.bad ? "alert" : "status"}
          style={{ bottom: `calc(${24 + i * 58}px + env(safe-area-inset-bottom))` }}
        >
          <Icon name={t.bad ? "alert" : "checkC"} size="s" />
          {t.text}
        </div>
      ))}
    </ToastCtx.Provider>
  );
}

export function useToast() {
  return useContext(ToastCtx);
}
