import { InputHTMLAttributes, forwardRef } from "react";

import { cn } from "@lib/utils";

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label?: string;
  error?: string;
}

const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ className, label, error, id, ...props }, ref) => {
    const inputId = id || props.name;
    return (
      <label className="flex w-full min-w-0 flex-col gap-1.5 text-sm">
        {label ? (
          <span className="font-medium text-[var(--color-ink)]">{label}</span>
        ) : null}
        <input
          ref={ref}
          id={inputId}
          className={cn(
            "box-border w-full min-w-0 max-w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2 text-[var(--color-ink)] outline-none transition focus:border-[var(--color-teal)] focus:ring-2 focus:ring-[var(--color-teal)]/20",
            error && "border-[var(--color-danger)]",
            className
          )}
          {...props}
          aria-invalid={Boolean(error)}
        />
        {error ? (
          <span className="text-xs text-[var(--color-danger)]">{error}</span>
        ) : null}
      </label>
    );
  }
);

Input.displayName = "Input";
export default Input;
