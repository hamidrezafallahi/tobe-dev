"use client";

import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";

import Icon from "@components/ui/Icon";
import { useI18n } from "@lib/i18n/useI18n";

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
    <div className="ov" role="dialog" aria-modal="true" aria-label={label ?? (typeof title === "string" ? title : undefined)}>
      <div className="scrim" onClick={onClose} />
      <div className="drawer" ref={ref} tabIndex={-1}>
        <div className="row between top">
          <div className="col" style={{ gap: 0, minWidth: 0 }}>
            {sub ? <span className="xs mut">{sub}</span> : null}
            <b className="h2">{title}</b>
          </div>
          <button type="button" className="btn ghost ic" onClick={onClose} aria-label={t("common.close")}>
            <Icon name="x" />
          </button>
        </div>
        {children}
        {footer ? <div className="row gap-s" style={{ marginTop: "auto" }}>{footer}</div> : null}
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
    <div className="ov" role="dialog" aria-modal="true" aria-label={typeof title === "string" ? title : undefined}>
      <div className="scrim" onClick={onClose} />
      <div className="modal">
        <div className="row between">
          <b className="h2">{title}</b>
          <button type="button" className="btn ghost ic" onClick={onClose} aria-label={t("common.close")}>
            <Icon name="x" />
          </button>
        </div>
        {children}
        {footer ? <div className="row gap-s mfoot">{footer}</div> : null}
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
    <div className="ov" role="dialog" aria-modal="true" aria-label={label}>
      <div className="scrim" onClick={onClose} />
      <div className={className ? `sheet ${className}` : "sheet"} style={style}>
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
          className={`toast${t.bad ? " bad" : ""}`}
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
