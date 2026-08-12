import { cn } from "@lib/utils";

export default function Avatar({
  name,
  size = "md",
  className,
}: {
  name: string;
  size?: "sm" | "md" | "lg";
  className?: string;
}) {
  const initials = name
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0])
    .join("")
    .toUpperCase();

  const sizes = {
    sm: "h-8 w-8 text-xs",
    md: "h-10 w-10 text-sm",
    lg: "h-14 w-14 text-base",
  };

  return (
    <div
      className={cn(
        "inline-flex items-center justify-center rounded-full bg-[var(--color-navy)] font-semibold text-white",
        sizes[size],
        className
      )}
      aria-hidden
    >
      {initials || "?"}
    </div>
  );
}
