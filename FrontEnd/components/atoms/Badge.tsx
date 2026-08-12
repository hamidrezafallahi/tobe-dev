import { cn } from "@lib/utils";

type Tone = "teal" | "navy" | "amber" | "danger" | "muted";

const tones: Record<Tone, string> = {
  teal: "bg-[var(--color-teal-soft)] text-[var(--color-teal-dark)]",
  navy: "bg-[var(--color-navy-soft)]/15 text-[var(--color-navy)]",
  amber: "bg-amber-100 text-amber-900",
  danger: "bg-red-100 text-red-800",
  muted: "bg-slate-100 text-slate-700",
};

export default function Badge({
  children,
  tone = "teal",
  className,
}: {
  children: React.ReactNode;
  tone?: Tone;
  className?: string;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-md px-2 py-0.5 text-xs font-medium",
        tones[tone],
        className
      )}
    >
      {children}
    </span>
  );
}
