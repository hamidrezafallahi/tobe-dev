import { cn } from "@lib/utils";

/** Read-only 1..5 star display. `value` may be fractional (rounded to nearest half for display). */
export default function RatingStars({
  value,
  label,
  size = "md",
  className,
}: {
  value: number;
  label: string;
  size?: "sm" | "md";
  className?: string;
}) {
  const rounded = Math.round(value * 2) / 2;
  return (
    <span
      role="img"
      aria-label={label}
      className={cn(
        "inline-flex items-center gap-0.5 leading-none",
        size === "sm" ? "text-sm" : "text-lg",
        className
      )}
      dir="ltr"
    >
      {[1, 2, 3, 4, 5].map((i) => (
        <span
          key={i}
          aria-hidden
          className={
            i <= rounded
              ? "text-amber-500"
              : i - 0.5 === rounded
                ? "bg-gradient-to-r from-amber-500 from-50% to-slate-300 to-50% bg-clip-text text-transparent"
                : "text-slate-300"
          }
        >
          ★
        </span>
      ))}
    </span>
  );
}
