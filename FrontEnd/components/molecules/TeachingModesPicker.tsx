"use client";

import { TEACHING_MODES, type TeachingMode } from "@models/index";

const labels: Record<TeachingMode, string> = {
  Online: "آنلاین",
  Private: "خصوصی",
  SemiPrivate: "نیمه‌خصوصی",
  Group: "کلاس عمومی (گروهی)",
};

/** Staff form control: multi-select of teaching modes. */
export default function TeachingModesPicker({
  value,
  onChange,
  legend = "نحوه تدریس",
}: {
  value: TeachingMode[];
  onChange: (value: TeachingMode[]) => void;
  legend?: string;
}) {
  function toggle(mode: TeachingMode) {
    onChange(
      value.includes(mode)
        ? value.filter((m) => m !== mode)
        : TEACHING_MODES.filter((m) => m === mode || value.includes(m))
    );
  }
  return (
    <fieldset className="flex flex-col gap-1.5 text-sm">
      <legend className="mb-1 font-medium text-[var(--color-ink)]">{legend}</legend>
      <div className="flex flex-wrap gap-2">
        {TEACHING_MODES.map((mode) => (
          <label
            key={mode}
            className="flex cursor-pointer items-center gap-2 rounded-lg border border-[var(--color-border)] px-3 py-1.5"
          >
            <input type="checkbox" checked={value.includes(mode)} onChange={() => toggle(mode)} />
            {labels[mode]}
          </label>
        ))}
      </div>
    </fieldset>
  );
}
