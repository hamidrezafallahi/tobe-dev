"use client";

import { cn } from "@lib/utils";

/** Accessible 1..5 star picker (radio group). */
export default function RatingInput({
  value,
  onChange,
  legend,
  starLabel,
}: {
  value: number;
  onChange: (value: number) => void;
  legend: string;
  starLabel: (count: number) => string;
}) {
  return (
    <fieldset className="flex flex-col gap-1.5 text-sm">
      <legend className="mb-1 font-medium text-[var(--color-ink)]">{legend}</legend>
      <div className="flex items-center gap-1" dir="ltr">
        {[1, 2, 3, 4, 5].map((i) => (
          <label
            key={i}
            className={cn(
              "cursor-pointer rounded-md px-1 text-2xl leading-none transition focus-within:outline focus-within:outline-2 focus-within:outline-[var(--color-teal)]",
              i <= value ? "text-amber-500" : "text-slate-300 hover:text-amber-300"
            )}
          >
            <input
              type="radio"
              name="rating"
              value={i}
              checked={value === i}
              onChange={() => onChange(i)}
              className="sr-only"
              aria-label={starLabel(i)}
            />
            <span aria-hidden>★</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}
