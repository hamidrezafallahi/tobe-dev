"use client";

import Image from "next/image";
import Link from "next/link";
import type { ReactNode } from "react";

import Icon from "@components/ui/Icon";
import { Pill, Skeleton, cx, type Opt, type Tone } from "@components/ui/kit";
import type { MessageKey } from "@lib/i18n/messages";
import { useI18n } from "@lib/i18n/useI18n";

/* Kit pieces that show words or numbers: client components so they follow the visitor's language. */

/* ─── Stars ────────────────────────────────────────────────────────── */
export function Stars({ value = 5 }: { value?: number }) {
  const { t, num } = useI18n();
  const r = Math.round(value);
  return (
    <span className="stars" role="img" aria-label={t("kit.outOfFive", { value: num(Math.round(value * 10) / 10) })}>
      {[1, 2, 3, 4, 5].map((i) => (
        <svg key={i} viewBox="0 0 24 24" className={i > r ? "o" : ""} aria-hidden="true">
          <path d="m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z" />
        </svg>
      ))}
    </span>
  );
}

/* ─── Progress bar & donut ────────────────────────────────────────── */
export function Bar({ value, tone, small, label }: { value: number; tone?: "" | "warn" | "bad" | "navy"; small?: boolean; label?: string }) {
  const { t } = useI18n();
  const v = Math.max(0, Math.min(100, value || 0));
  return (
    <div className={cx("bar", small && "s", tone)} role="img" aria-label={label ?? t("kit.percent", { value: Math.round(v) })}>
      <i style={{ ["--v" as string]: `${v}%` }} />
    </div>
  );
}
export function Donut({ value, label, large, color }: { value: number; label?: ReactNode; large?: boolean; color?: string }) {
  const { t, pct } = useI18n();
  const v = Math.max(0, Math.min(100, value || 0));
  return (
    <div
      className={cx("donut", large && "l")}
      style={{ ["--v" as string]: v, ...(color ? { ["--rc" as string]: color } : {}) }}
      role="img"
      aria-label={t("kit.percent", { value: Math.round(v) })}
    >
      <span>{label ?? pct(v)}</span>
    </div>
  );
}

/* ─── Money ────────────────────────────────────────────────────────── */
export function Money({ amount, currency }: { amount: number | null | undefined; currency?: string | null }) {
  const { grp, currencyLabel } = useI18n();
  if (amount === null || amount === undefined) return <span className="mut">—</span>;
  return (
    <span className="tabular-nums">
      {grp(amount)} <small>{currencyLabel(currency)}</small>
    </span>
  );
}

/* ─── Loading / error ─────────────────────────────────────────────── */
export function LoadingCards({ n = 3, h = 120 }: { n?: number; h?: number }) {
  const { t } = useI18n();
  return (
    <div className="flex flex-col gap-2" role="status" aria-label={t("common.loading")}>
      {Array.from({ length: n }, (_, i) => (
        <Skeleton key={i} h={h} />
      ))}
    </div>
  );
}
export function ErrorNote({ text, onRetry }: { text?: string | null; onRetry?: () => void }) {
  const { t } = useI18n();
  return (
    <div className="note bad" role="alert">
      <Icon name="alert" />
      <span className="sm min-w-0 flex-1">{text ?? t("kit.loadFailed")}</span>
      {onRetry ? (
        <button type="button" className="btn sec sm" onClick={onRetry}>
          {t("common.retry")}
        </button>
      ) : null}
    </div>
  );
}

/* ─── Breadcrumbs ─────────────────────────────────────────────────── */
export type Crumb = [label: string, href?: string];
export function Crumbs({ items }: { items: Crumb[] }) {
  const { t } = useI18n();
  return (
    <nav className="crumbs" aria-label={t("kit.breadcrumb")}>
      {items.map(([label, href], i) => (
        <span key={`${label}-${i}`} className="flex items-center gap-1">
          {i ? <Icon name="chevL" size="s" /> : null}
          {href ? <Link href={href}>{label}</Link> : <span aria-current="page">{label}</span>}
        </span>
      ))}
    </nav>
  );
}

/* ─── Form field ──────────────────────────────────────────────────── */
export function Field({
  label,
  hint,
  optional,
  error,
  children,
  className,
  htmlFor,
}: {
  label: ReactNode;
  hint?: ReactNode;
  optional?: boolean;
  error?: string | null;
  children: ReactNode;
  className?: string;
  htmlFor?: string;
}) {
  const { t } = useI18n();
  return (
    <label className={cx("fld", className)} htmlFor={htmlFor}>
      <span className="lbl">
        {label}
        {optional ? <span className="opt"> ({t("common.optional")})</span> : null}
      </span>
      {children}
      {error ? (
        <span className="errmsg">
          <Icon name="alert" size="s" />
          {error}
        </span>
      ) : hint ? (
        <span className="hint">{hint}</span>
      ) : null}
    </label>
  );
}

/* ─── Tabs / chips ────────────────────────────────────────────────── */
export function Tabs<T extends string>({
  items,
  value,
  onChange,
  label,
}: {
  items: Opt<T>[];
  value: T;
  onChange: (v: T) => void;
  label?: string;
}) {
  const { num } = useI18n();
  return (
    <div className="tabs" role="tablist" aria-label={label}>
      {items.map((it) => (
        <button
          key={it.value}
          type="button"
          role="tab"
          aria-selected={it.value === value}
          className={it.value === value ? "on" : ""}
          onClick={() => onChange(it.value)}
        >
          {it.icon ? <Icon name={it.icon} size="s" /> : null}
          {it.label}
          {it.count !== undefined ? <span className="cnt">{num(it.count)}</span> : null}
        </button>
      ))}
    </div>
  );
}

export function Chips<T extends string>({
  items,
  value,
  onChange,
  scroll,
  label,
}: {
  items: Opt<T>[];
  value: T | T[];
  onChange: (v: T) => void;
  scroll?: boolean;
  label?: string;
}) {
  const { num } = useI18n();
  const isOn = (v: T) => (Array.isArray(value) ? value.includes(v) : value === v);
  return (
    <div className={cx("chips", scroll && "scroll")} role="group" aria-label={label}>
      {items.map((it) => (
        <button
          key={it.value}
          type="button"
          className={cx("chip", isOn(it.value) && "on")}
          aria-pressed={isOn(it.value)}
          onClick={() => onChange(it.value)}
        >
          {it.icon ? <Icon name={it.icon} size="s" /> : null}
          {it.label}
          {it.count !== undefined ? <span className="c">{num(it.count)}</span> : null}
        </button>
      ))}
    </div>
  );
}

/* ─── Steps ────────────────────────────────────────────────────────── */
export function Steps({ labels, current }: { labels: string[]; current: number }) {
  const { t, num } = useI18n();
  return (
    <div className="steps" aria-label={t("kit.steps")}>
      {labels.map((label, i) => {
        const n = i + 1;
        return (
          <span key={label} className="flex items-center gap-2" style={{ flex: i ? 1 : undefined }}>
            {i ? <span className={cx("ln", current > i && "done")} /> : null}
            <span className={cx("st", current === n && "on", current > n && "done")} aria-current={current === n ? "step" : undefined}>
              <b>{current > n ? <Icon name="check" size="s" /> : num(n)}</b>
              <span>{label}</span>
            </span>
          </span>
        );
      })}
    </div>
  );
}

/* ─── Logo ─────────────────────────────────────────────────────────── */
export function Logo({
  sub,
  href = "/",
  wordmark = true,
  size = 40,
}: {
  /** Line under the wordmark; defaults to "language college". */
  sub?: string;
  href?: string | null;
  /** false shows the round emblem alone (public header and footer); its display size is set in CSS. */
  wordmark?: boolean;
  /** Intrinsic size of the emblem image, so the served file is sharp at the size the CSS draws. */
  size?: number;
}) {
  const { t } = useI18n();
  const inner = (
    <>
      <Image className="mk" src="/logo.webp" alt={t("kit.logoAlt")} width={size} height={size} priority />
      {wordmark ? (
        <span className="wm">
          <b>To be</b>
          <span>{sub ?? t("kit.logoSub")}</span>
        </span>
      ) : null}
    </>
  );
  const cls = wordmark ? "logo" : "logo mark";
  return href ? (
    <Link className={cls} href={href} aria-label={t("kit.logoHome")}>
      {inner}
    </Link>
  ) : (
    <span className={cls}>{inner}</span>
  );
}

/* ─── Simple bar chart (to scale) ─────────────────────────────────── */
export function ColsChart({
  series,
  max,
  height = 180,
  ticks,
  fmt,
  label,
}: {
  series: Array<{ label: string; value: number; value2?: number; color?: string }>;
  max: number;
  height?: number;
  ticks?: number[];
  fmt?: (n: number) => string;
  label: string;
}) {
  const { num } = useI18n();
  const format = fmt ?? ((n: number) => num(n));
  const m = Math.max(1, max);
  const tk = ticks ?? [0, m / 2, m];
  return (
    <div className="flex flex-col gap-2" role="img" aria-label={label}>
      <div style={{ display: "grid", gridTemplateColumns: "auto minmax(0,1fr)", gap: 10 }}>
        <div style={{ position: "relative", height, width: 44 }} className="xs faint">
          {tk.map((v) => (
            <span key={v} style={{ position: "absolute", insetInlineEnd: 0, bottom: (v / m) * height - 8 }}>
              {format(v)}
            </span>
          ))}
        </div>
        <div
          style={{
            position: "relative",
            height,
            display: "flex",
            alignItems: "flex-end",
            gap: 14,
            borderBottom: "1px solid var(--line)",
            background: `linear-gradient(var(--line-2) 1px,transparent 1px) 0 0/100% ${height / 2}px`,
          }}
        >
          {series.map((s) => (
            <div key={s.label} style={{ flex: 1, display: "flex", flexDirection: "column", justifyContent: "flex-end", height: "100%", minWidth: 0 }} title={s.label}>
              <div style={{ height: `${((s.value2 ?? 0) / m) * 100}%`, background: "var(--line)", borderRadius: "6px 6px 0 0" }} />
              <div style={{ height: `${(s.value / m) * 100}%`, background: s.color ?? "var(--teal)", borderRadius: s.value2 ? 0 : "6px 6px 0 0" }} />
            </div>
          ))}
        </div>
      </div>
      <div style={{ display: "grid", gridTemplateColumns: "auto minmax(0,1fr)", gap: 10 }}>
        <span style={{ width: 44 }} />
        <div style={{ display: "flex", gap: 14 }}>
          {series.map((s) => (
            <span key={s.label} className="xs mut" style={{ flex: 1, textAlign: "center", minWidth: 0, whiteSpace: "nowrap", overflow: "hidden", textOverflow: "ellipsis" }}>
              {s.label}
            </span>
          ))}
        </div>
      </div>
    </div>
  );
}

/* ─── Enrollment / invoice status pills ───────────────────────────── */
export const ENROLL_TONE: Record<string, [MessageKey, Tone]> = {
  Active: ["kit.enroll.Active", "ok"],
  PendingPayment: ["kit.enroll.PendingPayment", "warn"],
  Suspended: ["kit.enroll.Suspended", "navy"],
  Dropped: ["kit.enroll.Dropped", "bad"],
  Completed: ["kit.enroll.Completed", "teal"],
  TransferredOut: ["kit.enroll.TransferredOut", "out"],
};
export const INVOICE_TONE: Record<string, [MessageKey, Tone]> = {
  Draft: ["kit.invoice.Draft", ""],
  Issued: ["kit.invoice.Issued", "navy"],
  PartiallyPaid: ["kit.invoice.PartiallyPaid", "warn"],
  Paid: ["kit.invoice.Paid", "ok"],
  Void: ["kit.invoice.Void", "out"],
  Overdue: ["kit.invoice.Overdue", "bad"],
};
/** Pill for a status from a [label key, tone] map; unknown statuses show as they come. */
export function StatusPill({ map, status, dot }: { map: Record<string, [MessageKey, Tone]>; status: string; dot?: boolean }) {
  const { t } = useI18n();
  const entry = map[status];
  return (
    <Pill tone={entry?.[1] ?? ""} dot={dot}>
      {entry ? t(entry[0]) : status}
    </Pill>
  );
}
