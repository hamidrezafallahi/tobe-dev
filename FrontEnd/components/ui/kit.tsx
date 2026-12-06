import Link from "next/link";
import type { CSSProperties, ReactNode } from "react";

import Icon, { type IconName } from "@components/ui/Icon";
import { Crumbs, type Crumb } from "@components/ui/kitClient";

export { Icon };
export type { IconName };
// Pieces that show words or numbers follow the visitor's language, so they are client components.
export {
  Bar,
  Chips,
  ColsChart,
  Crumbs,
  Donut,
  ENROLL_TONE,
  ErrorNote,
  Field,
  INVOICE_TONE,
  LoadingCards,
  Logo,
  Money,
  Stars,
  StatusPill,
  Steps,
  Tabs,
} from "@components/ui/kitClient";
export type { Crumb } from "@components/ui/kitClient";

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
      <div className="k-v tabular-nums">{value}</div>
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

/* ─── Empty / skeleton ───────────────────────────────────────── */
export function Empty({ icon = "inbox", title, text, action }: { icon?: IconName; title: string; text?: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-2.5 px-5 py-10 text-center text-(--muted)">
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

/* ─── Page head ───────────────────────────────────────────────────── */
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
      <div className="flex flex-col gap-1 min-w-0 flex-1" style={{ minWidth: "min(100%,300px)" }}>
        {crumbs ? <Crumbs items={crumbs} /> : null}
        <h1 className={cx("h1", latin && "lat ltr")} style={latin ? { textAlign: "start" } : undefined}>
          {title}
        </h1>
        {sub ? <p className="mut">{sub}</p> : null}
      </div>
      {actions ? <div className="acts">{actions}</div> : null}
    </div>
  );
}

/* ─── Form bits ────────────────────────────────────────────────────── */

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
      <span className="sr-only">{placeholder}</span>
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
          className={cx(it.value === value && "on", stretch && "min-w-0 flex-1")}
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
