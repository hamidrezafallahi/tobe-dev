import Image from "next/image";
import Link from "next/link";
import type { CSSProperties, ReactNode } from "react";

import Icon, { type IconName } from "@components/ui/Icon";
import { fa, grp, pct, currencyLabel } from "@lib/fa";

export { Icon };
export type { IconName };

export function cx(...parts: Array<string | false | null | undefined>) {
  return parts.filter(Boolean).join(" ");
}

/* ─── CEFR level badge ─────────────────────────────────────────────── */
export function lvlTone(level?: string | null) {
  const l = level ?? "";
  if (/^C/.test(l)) return "c";
  if (/^B/.test(l)) return "b";
  if (/^Pre/i.test(l)) return "p";
  return "a";
}
export function Lvl({ level, large, className }: { level?: string | null; large?: boolean; className?: string }) {
  if (!level) return null;
  return <span className={cx("lvl", lvlTone(level), large && "l", className)}>{level}</span>;
}

/* ─── Pill ─────────────────────────────────────────────────────────── */
export type Tone = "" | "ok" | "warn" | "bad" | "live" | "teal" | "navy" | "out" | "hand";
export function Pill({
  children,
  tone = "",
  dot,
  icon,
  className,
  style,
  title,
}: {
  children: ReactNode;
  tone?: Tone;
  dot?: boolean;
  icon?: IconName;
  className?: string;
  style?: CSSProperties;
  title?: string;
}) {
  return (
    <span className={cx("pill", tone, className)} style={style} title={title}>
      {dot ? <span className="dot" /> : null}
      {icon ? <Icon name={icon} size="s" /> : null}
      {children}
    </span>
  );
}

/* ─── Avatar ───────────────────────────────────────────────────────── */
export function avatarColor(name: string) {
  let s = 0;
  for (const ch of name) s += ch.charCodeAt(0);
  return `var(--av${1 + (s % 5)})`;
}
export function Av({
  name,
  size,
  src,
  className,
}: {
  name: string;
  size?: "s" | "l" | "xl";
  src?: string | null;
  className?: string;
}) {
  const n = (name || "?").trim();
  return (
    <span className={cx("av", size, className)} style={{ background: avatarColor(n) }} aria-hidden="true">
      {src ? (
        // eslint-disable-next-line @next/next/no-img-element
        <img src={src} alt="" />
      ) : (
        n[0]
      )}
    </span>
  );
}
export function Avs({ names, size = "s", max = 5 }: { names: string[]; size?: "s" | "l"; max?: number }) {
  return (
    <span className="avs">
      {names.slice(0, max).map((n, i) => (
        <Av key={`${n}-${i}`} name={n} size={size} />
      ))}
    </span>
  );
}

/* ─── Stars ────────────────────────────────────────────────────────── */
export function Stars({ value = 5 }: { value?: number }) {
  const r = Math.round(value);
  return (
    <span className="stars" role="img" aria-label={`${fa(Math.round(value * 10) / 10)} از ۵`}>
      {[1, 2, 3, 4, 5].map((i) => (
        <svg key={i} viewBox="0 0 24 24" className={i > r ? "o" : ""} aria-hidden="true">
          <path d="m12 3 2.7 5.6 6.1.8-4.5 4.2 1.1 6.1L12 16.8l-5.4 2.9 1.1-6.1-4.5-4.2 6.1-.8z" />
        </svg>
      ))}
    </span>
  );
}

/* ─── Placeholder / image box ─────────────────────────────────────── */
export function Ph({
  label,
  icon = "image",
  style,
  className,
  src,
  alt,
}: {
  label?: string;
  icon?: IconName;
  style?: CSSProperties;
  className?: string;
  src?: string | null;
  alt?: string;
}) {
  return (
    <div className={cx("ph", className)} style={style}>
      {src ? (
        // eslint-disable-next-line @next/next/no-img-element
        <img src={src} alt={alt ?? ""} loading="lazy" />
      ) : (
        <span>
          <Icon name={icon} size="s" />
          {label}
        </span>
      )}
    </div>
  );
}

/* ─── Progress bar & donut ────────────────────────────────────────── */
export function Bar({ value, tone, small, label }: { value: number; tone?: "" | "warn" | "bad" | "navy"; small?: boolean; label?: string }) {
  const v = Math.max(0, Math.min(100, value || 0));
  return (
    <div className={cx("bar", small && "s", tone)} role="img" aria-label={label ?? `${fa(Math.round(v))} درصد`}>
      <i style={{ ["--v" as string]: `${v}%` }} />
    </div>
  );
}
export function Donut({ value, label, large, color }: { value: number; label?: ReactNode; large?: boolean; color?: string }) {
  const v = Math.max(0, Math.min(100, value || 0));
  return (
    <div
      className={cx("donut", large && "l")}
      style={{ ["--v" as string]: v, ...(color ? { ["--rc" as string]: color } : {}) }}
      role="img"
      aria-label={`${fa(Math.round(v))} درصد`}
    >
      <span>{label ?? pct(v)}</span>
    </div>
  );
}

/* ─── KPI tile ─────────────────────────────────────────────────────── */
export function Kpi({
  label,
  value,
  delta,
  icon,
  tone = "",
  deltaTone,
  href,
}: {
  label: ReactNode;
  value: ReactNode;
  delta?: ReactNode;
  icon?: IconName;
  tone?: "" | "navy" | "warn" | "bad" | "ok";
  deltaTone?: "up" | "dn";
  href?: string;
}) {
  const body = (
    <>
      <div className="k-l">
        {icon ? (
          <span className={cx("ico sm", tone)}>
            <Icon name={icon} size="s" />
          </span>
        ) : null}
        {label}
      </div>
      <div className="k-v num">{value}</div>
      {delta ? <div className={cx("k-d", deltaTone)}>{delta}</div> : null}
    </>
  );
  return href ? (
    <Link href={href} className="kpi">
      {body}
    </Link>
  ) : (
    <div className="kpi">{body}</div>
  );
}

/* ─── Money ────────────────────────────────────────────────────────── */
export function Money({ amount, currency }: { amount: number | null | undefined; currency?: string | null }) {
  if (amount === null || amount === undefined) return <span className="mut">—</span>;
  return (
    <span className="num">
      {grp(amount)} <small>{currencyLabel(currency)}</small>
    </span>
  );
}

/* ─── Empty / loading / error ─────────────────────────────────────── */
export function Empty({ icon = "inbox", title, text, action }: { icon?: IconName; title: string; text?: string; action?: ReactNode }) {
  return (
    <div className="empty">
      <span className="ico l">
        <Icon name={icon} size="l" />
      </span>
      <div className="h3">{title}</div>
      {text ? <p className="sm">{text}</p> : null}
      {action}
    </div>
  );
}
export function Skeleton({ h = 18, w = "100%", style }: { h?: number; w?: number | string; style?: CSSProperties }) {
  return <div className="skel" style={{ height: h, width: w, ...style }} aria-hidden="true" />;
}
export function LoadingCards({ n = 3, h = 120 }: { n?: number; h?: number }) {
  return (
    <div className="col gap-s" role="status" aria-label="در حال بارگذاری">
      {Array.from({ length: n }, (_, i) => (
        <Skeleton key={i} h={h} />
      ))}
    </div>
  );
}
export function ErrorNote({ text = "دریافت اطلاعات ممکن نشد. دوباره تلاش کنید.", onRetry }: { text?: string; onRetry?: () => void }) {
  return (
    <div className="note bad" role="alert">
      <Icon name="alert" />
      <span className="sm grow">{text}</span>
      {onRetry ? (
        <button type="button" className="btn sec sm" onClick={onRetry}>
          تلاش دوباره
        </button>
      ) : null}
    </div>
  );
}

/* ─── Breadcrumbs & page head ─────────────────────────────────────── */
export type Crumb = [label: string, href?: string];
export function Crumbs({ items }: { items: Crumb[] }) {
  return (
    <nav className="crumbs" aria-label="مسیر">
      {items.map(([label, href], i) => (
        <span key={`${label}-${i}`} className="row gap-xs">
          {i ? <Icon name="chevL" size="s" /> : null}
          {href ? <Link href={href}>{label}</Link> : <span aria-current="page">{label}</span>}
        </span>
      ))}
    </nav>
  );
}
export function PageHead({
  title,
  sub,
  actions,
  crumbs,
  latin,
}: {
  title: ReactNode;
  sub?: ReactNode;
  actions?: ReactNode;
  crumbs?: Crumb[];
  latin?: boolean;
}) {
  return (
    <div className="phd">
      <div className="col gap-xs grow" style={{ minWidth: "min(100%,300px)" }}>
        {crumbs ? <Crumbs items={crumbs} /> : null}
        <h1 className={cx("h1", latin && "lat ltr")} style={latin ? { textAlign: "right" } : undefined}>
          {title}
        </h1>
        {sub ? <p className="mut">{sub}</p> : null}
      </div>
      {actions ? <div className="acts">{actions}</div> : null}
    </div>
  );
}

/* ─── Form bits ────────────────────────────────────────────────────── */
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
  return (
    <label className={cx("fld", className)} htmlFor={htmlFor}>
      <span className="lbl">
        {label}
        {optional ? <span className="opt"> (اختیاری)</span> : null}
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

export function Switch({
  on,
  onChange,
  label,
  disabled,
}: {
  on: boolean;
  onChange?: (next: boolean) => void;
  label: string;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={on}
      aria-label={label}
      disabled={disabled}
      className={cx("switch", on && "on")}
      onClick={() => onChange?.(!on)}
    />
  );
}

export function SearchBox({
  value,
  onChange,
  placeholder,
  className,
  onKeyDown,
  autoFocus,
}: {
  value: string;
  onChange: (v: string) => void;
  placeholder: string;
  className?: string;
  onKeyDown?: (e: React.KeyboardEvent<HTMLInputElement>) => void;
  autoFocus?: boolean;
}) {
  return (
    <label className={cx("inpw search", className)}>
      <span className="sr">{placeholder}</span>
      <Icon name="search" size="s" />
      <input
        className="inp"
        type="search"
        placeholder={placeholder}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        onKeyDown={onKeyDown}
        autoFocus={autoFocus}
      />
    </label>
  );
}

/* ─── Tabs / segmented / chips ────────────────────────────────────── */
export type Opt<T extends string> = { value: T; label: ReactNode; count?: number; icon?: IconName };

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
          {it.count !== undefined ? <span className="cnt">{fa(it.count)}</span> : null}
        </button>
      ))}
    </div>
  );
}

export function Seg<T extends string>({
  items,
  value,
  onChange,
  label,
  stretch,
}: {
  items: Opt<T>[];
  value: T;
  onChange: (v: T) => void;
  label?: string;
  stretch?: boolean;
}) {
  return (
    <div className="seg" role="group" aria-label={label} style={stretch ? { width: "100%" } : undefined}>
      {items.map((it) => (
        <button
          key={it.value}
          type="button"
          aria-pressed={it.value === value}
          className={cx(it.value === value && "on", stretch && "grow")}
          style={stretch ? { justifyContent: "center" } : undefined}
          onClick={() => onChange(it.value)}
        >
          {it.icon ? <Icon name={it.icon} size="s" /> : null}
          {it.label}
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
          {it.count !== undefined ? <span className="c">{fa(it.count)}</span> : null}
        </button>
      ))}
    </div>
  );
}

/* ─── Steps ────────────────────────────────────────────────────────── */
export function Steps({ labels, current }: { labels: string[]; current: number }) {
  return (
    <div className="steps" aria-label="مراحل">
      {labels.map((t, i) => {
        const n = i + 1;
        return (
          <span key={t} className="row gap-s" style={{ flex: i ? 1 : undefined }}>
            {i ? <span className={cx("ln", current > i && "done")} /> : null}
            <span className={cx("st", current === n && "on", current > n && "done")} aria-current={current === n ? "step" : undefined}>
              <b>{current > n ? <Icon name="check" size="s" /> : fa(n)}</b>
              <span>{t}</span>
            </span>
          </span>
        );
      })}
    </div>
  );
}

/* ─── Logo ─────────────────────────────────────────────────────────── */
export function Logo({
  sub = "کالج زبان",
  href = "/",
  wordmark = true,
  size = 40,
}: {
  sub?: string;
  href?: string | null;
  /** false shows the round emblem alone (public header and footer); its display size is set in CSS. */
  wordmark?: boolean;
  /** Intrinsic size of the emblem image, so the served file is sharp at the size the CSS draws. */
  size?: number;
}) {
  const inner = (
    <>
      <Image className="mk" src="/logo.webp" alt="لوگوی Tobe & 2b" width={size} height={size} priority />
      {wordmark ? (
        <span className="wm">
          <b>To be</b>
          <span>{sub}</span>
        </span>
      ) : null}
    </>
  );
  const cls = wordmark ? "logo" : "logo mark";
  return href ? (
    <Link className={cls} href={href} aria-label="tobe — خانه">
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
  fmt = (n: number) => fa(n),
  label,
}: {
  series: Array<{ label: string; value: number; value2?: number; color?: string }>;
  max: number;
  height?: number;
  ticks?: number[];
  fmt?: (n: number) => string;
  label: string;
}) {
  const m = Math.max(1, max);
  const t = ticks ?? [0, m / 2, m];
  return (
    <div className="col gap-s" role="img" aria-label={label}>
      <div style={{ display: "grid", gridTemplateColumns: "auto minmax(0,1fr)", gap: 10 }}>
        <div style={{ position: "relative", height, width: 44 }} className="xs faint">
          {t.map((v) => (
            <span key={v} style={{ position: "absolute", insetInlineEnd: 0, bottom: (v / m) * height - 8 }}>
              {fmt(v)}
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
export const ENROLL_TONE: Record<string, [string, Tone]> = {
  Active: ["فعال", "ok"],
  PendingPayment: ["در انتظار پرداخت", "warn"],
  Suspended: ["تعلیق", "navy"],
  Dropped: ["انصراف", "bad"],
  Completed: ["تکمیل‌شده", "teal"],
  TransferredOut: ["منتقل‌شده", "out"],
};
export const INVOICE_TONE: Record<string, [string, Tone]> = {
  Draft: ["پیش‌نویس", ""],
  Issued: ["صادرشده", "navy"],
  PartiallyPaid: ["پرداخت جزئی", "warn"],
  Paid: ["پرداخت‌شده", "ok"],
  Void: ["باطل", "out"],
  Overdue: ["معوق", "bad"],
};
export function StatusPill({ map, status, dot }: { map: Record<string, [string, Tone]>; status: string; dot?: boolean }) {
  const [label, tone] = map[status] ?? [status, ""];
  return (
    <Pill tone={tone} dot={dot}>
      {label}
    </Pill>
  );
}
