"use client";

import { DatePicker } from "react-persian-range-picker";
import type { DatePickerValue } from "react-persian-range-picker";

function dateToTimestamp(value: string) {
  if (!value) return null;
  const timestamp = new Date(`${value}T00:00:00`).getTime();
  return Number.isFinite(timestamp) ? timestamp : null;
}

function timestampToDate(value: DatePickerValue) {
  if (value == null) return "";
  const date = new Date(typeof value === "number" ? value : value);
  if (Number.isNaN(date.getTime())) return "";
  const pad = (part: number) => String(part).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export default function PersianDatePicker({
  label,
  value,
  onChange,
  required = false,
  disabled = false,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
  disabled?: boolean;
}) {
  return (
    <div className="persian-date-picker-field">
      <span className="mb-1.5 block text-sm font-medium text-[var(--color-ink)]">
        {label}
        {required ? <span aria-hidden="true"> *</span> : null}
      </span>
      <DatePicker
        calendarType="jalali"
        locale="fa"
        exportType="timeStamp"
        showMask
        allowClear={!required}
        value={dateToTimestamp(value)}
        onChange={(next) => onChange(timestampToDate(next))}
        disabled={disabled}
        primaryColor="var(--color-teal)"
        highlightColor="var(--color-teal-soft)"
        className="persian-date-picker-button"
      />
      <input
        tabIndex={-1}
        aria-hidden="true"
        required={required}
        value={value}
        onChange={() => undefined}
        className="sr-only"
      />
    </div>
  );
}
