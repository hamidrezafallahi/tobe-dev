"use client";

import { CEFR_LEVELS } from "@models/index";
import { useGetData } from "@services/apiService";

export default function CefrLevelSelect({
  value,
  onChange,
  required,
}: {
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
}) {
  const { data } = useGetData<string[]>({ url: "Levels" });
  const levels =
    Array.isArray(data?.data) && data.data.length > 0
      ? data.data
      : [...CEFR_LEVELS];

  return (
    <label className="flex w-full flex-col gap-1.5 text-sm">
      <span className="font-medium text-[var(--color-ink)]">سطح (CEFR)</span>
      <select
        className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        required={required}
      >
        {levels.map((code) => (
          <option key={code} value={code}>
            {code}
          </option>
        ))}
      </select>
    </label>
  );
}
