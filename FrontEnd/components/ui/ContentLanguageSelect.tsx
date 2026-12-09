"use client";

import { useId, useState } from "react";

import { useI18n } from "@lib/i18n/useI18n";
import { ENGLISH_LANGUAGE, type ContentLanguage } from "@lib/contentLanguages";
import { useAction, useApi } from "@lib/useApi";

const endpoint = "ContentLanguages";

export function useContentLanguages(enabled = true) {
  return useApi<ContentLanguage[]>(enabled ? endpoint : null);
}

export default function ContentLanguageSelect({
  value, onChange, languages, allowAll = false, allowAdd = false, disabled = false,
}: {
  value: number | null;
  onChange: (id: number) => void;
  languages?: readonly ContentLanguage[] | null;
  allowAll?: boolean;
  allowAdd?: boolean;
  disabled?: boolean;
}) {
  const { locale } = useI18n();
  const fa = locale === "fa";
  const id = useId();
  const [adding, setAdding] = useState(false);
  const [name, setName] = useState("");
  const [added, setAdded] = useState<ContentLanguage | null>(null);
  const { run, busy } = useAction();
  const options = languages ?? [ENGLISH_LANGUAGE];
  const missing = value && !options.some((language) => language.id === value);
  const label = fa ? "زبان" : "Language";

  async function addLanguage() {
    if (!name.trim() || busy || disabled) return;
    const result = await run<ContentLanguage>(endpoint, "POST", { name: name.trim() });
    if (!result.ok || !result.data) return;
    setAdded(result.data);
    onChange(result.data.id);
    setAdding(false);
    setName("");
  }

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="sm">{label}</label>
      <div className="flex flex-wrap items-center gap-2">
        <select id={id} className="inp w-auto max-w-full" value={value ?? 0} disabled={disabled || busy} onChange={(e) => onChange(Number(e.target.value))}>
          {allowAll ? <option value={0}>{fa ? "همهٔ زبان‌ها" : "All languages"}</option> : null}
          {missing ? <option value={value}>{added?.id === value ? added.name : label}</option> : null}
          {options.map((language) => <option key={language.id} value={language.id}>{language.name}</option>)}
        </select>
        {allowAdd && !adding ? (
          <button type="button" className="btn sec sm" disabled={disabled} onClick={() => setAdding(true)}>
            {fa ? "افزودن زبان" : "Add a language"}
          </button>
        ) : null}
      </div>
      {allowAdd && adding ? (
        <div className="flex flex-wrap items-center gap-2">
          <input
            className="inp min-w-0 flex-1"
            autoFocus
            aria-label={fa ? "نام زبان جدید" : "New language name"}
            placeholder={fa ? "مثلاً فرانسوی" : "e.g. French"}
            dir="auto"
            maxLength={80}
            value={name}
            disabled={busy || disabled}
            onChange={(e) => setName(e.target.value)}
            onKeyDown={(e) => {
              if (e.key !== "Enter") return;
              e.preventDefault();
              void addLanguage();
            }}
          />
          <button type="button" className="btn pri sm" disabled={busy || disabled || !name.trim()} onClick={() => void addLanguage()}>
            {fa ? "افزودن و انتخاب" : "Add and select"}
          </button>
          <button type="button" className="btn ghost sm" disabled={busy} onClick={() => { setAdding(false); setName(""); }}>
            {fa ? "لغو" : "Cancel"}
          </button>
        </div>
      ) : null}
    </div>
  );
}
