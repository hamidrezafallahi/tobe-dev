"use client";

import { DatePicker } from "react-persian-range-picker";
import type { DatePickerValue } from "react-persian-range-picker";

function toTimestamp(value: string) {
  const date = value ? new Date(`${value}T00:00:00`) : null;
  return date && Number.isFinite(date.getTime()) ? date.getTime() : null;
}

function toDate(value: DatePickerValue) {
  if (value == null) return "";
  const date = new Date(typeof value === "number" ? value : value);
  if (Number.isNaN(date.getTime())) return "";
  const pad = (part: number) => String(part).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export default function PersianDateTimePicker({
  label,
  value,
  onChange,
  required = false,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
}) {
  const [date, time = "00:00"] = value.split("T");

  function updateDate(nextDate: DatePickerValue) {
    const next = toDate(nextDate);
    onChange(next ? `${next}T${time}` : "");
  }

  return (
    <div className="grid gap-2 sm:grid-cols-[minmax(0,1fr)_7rem] sm:items-end">
      <div>
        <span className="mb-1.5 block text-sm font-medium text-[var(--color-ink)]">
          {label}
          {required ? <span aria-hidden="true"> *</span> : null}
        </span>
        <DatePicker
          calendarType="jalali"
          locale="fa"
          exportType="timeStamp"
          showMask
          value={toTimestamp(date)}
          onChange={updateDate}
          primaryColor="var(--color-teal)"
          highlightColor="var(--color-teal-soft)"
          className="persian-date-picker-button"
        />
      </div>
      <label className="block text-sm">
        <span className="mb-1.5 block text-[var(--color-ink-muted)]">ساعت</span>
        <input
          type="time"
          value={time}
          onChange={(event) => onChange(date ? `${date}T${event.target.value}` : "")}
          required={required}
          className="w-full rounded-lg border border-[var(--color-border)] bg-white px-3 py-2"
        />
      </label>
    </div>
  );
}
