import { cn } from "@lib/utils";

const sizes = {
  md: "h-14 w-14 text-base",
  xl: "h-24 w-24 text-2xl",
} as const;

/** Teacher photo from an admin-entered URL, with an initials fallback. */
export default function ProfilePhoto({
  src,
  name,
  size = "md",
  className,
}: {
  src?: string | null;
  name: string;
  size?: keyof typeof sizes;
  className?: string;
}) {
  if (!src) {
    const initials = name
      .split(" ")
      .filter(Boolean)
      .slice(0, 2)
      .map((p) => p[0])
      .join("")
      .toUpperCase();
    return (
      <div
        aria-hidden
        className={cn(
          "inline-flex items-center justify-center rounded-full bg-[var(--color-navy)] font-semibold text-white",
          sizes[size],
          className
        )}
      >
        {initials || "?"}
      </div>
    );
  }
  return (
    // eslint-disable-next-line @next/next/no-img-element -- admin-entered external URLs
    <img
      src={src}
      alt={name}
      loading="lazy"
      className={cn("rounded-full object-cover", sizes[size], className)}
    />
  );
}
