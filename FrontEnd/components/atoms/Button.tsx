import { ButtonHTMLAttributes } from "react";

import { cn } from "@lib/utils";

type Variant = "primary" | "secondary" | "ghost" | "danger" | "outline";
type Size = "sm" | "md" | "lg";

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
  size?: Size;
}

const variants: Record<Variant, string> = {
  primary:
    "bg-[var(--color-teal)] text-white hover:bg-[var(--color-teal-dark)] shadow-sm",
  secondary:
    "bg-[var(--color-navy)] text-white hover:bg-[var(--color-navy-soft)]",
  ghost: "bg-transparent text-[var(--color-ink)] hover:bg-black/5",
  danger: "bg-[var(--color-danger)] text-white hover:opacity-90",
  outline:
    "border border-[var(--color-border)] bg-transparent text-[var(--color-ink)] hover:bg-black/5",
};

const sizes: Record<Size, string> = {
  sm: "px-3 py-1.5 text-sm",
  md: "px-4 py-2 text-sm",
  lg: "px-5 py-2.5 text-base",
};

export default function Button({
  className,
  variant = "primary",
  size = "md",
  type = "button",
  ...props
}: ButtonProps) {
  return (
    <button
      type={type}
      className={cn(
        "inline-flex items-center justify-center gap-2 rounded-lg font-medium transition focus-visible:outline disabled:cursor-not-allowed disabled:opacity-50",
        variants[variant],
        sizes[size],
        className
      )}
      {...props}
    />
  );
}
