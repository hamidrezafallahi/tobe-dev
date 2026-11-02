"use client";

import { useState } from "react";

import { Icon } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import { HEX } from "@lib/theme";

/**
 * Round swatch (opens the native colour picker) plus a hex box. The hex box only commits complete #rrggbb
 * values; while typing an incomplete one it shows the error state and reverts on blur.
 */
export default function ColorField({
  value,
  onChange,
  label,
  original,
}: {
  value: string;
  onChange: (hex: string) => void;
  label: string;
  /** When set and different from `value`, a revert button appears. */
  original?: string;
}) {
  const { t } = useI18n();
  // What is typed while it is not a complete colour yet; once `value` changes the box shows `value` again.
  const [typing, setTyping] = useState<{ base: string; text: string } | null>(null);
  const text = typing && typing.base === value ? typing.text : value;
  const valid = HEX.test(text);
  const changed = original !== undefined && original.toLowerCase() !== value.toLowerCase();

  function commit(raw: string) {
    const next = raw.trim().startsWith("#") ? raw.trim() : `#${raw.trim()}`;
    setTyping({ base: value, text: next });
    if (HEX.test(next)) onChange(next.toLowerCase());
  }

  return (
    <span className="clr">
      <label className="sw" style={{ background: value }} title={label}>
        <input type="color" value={value.toLowerCase()} onChange={(e) => onChange(e.target.value.toLowerCase())} aria-label={label} />
      </label>
      <input
        className={valid ? "inp" : "inp err"}
        value={text}
        maxLength={7}
        spellCheck={false}
        autoComplete="off"
        aria-label={t("theme.hexOf", { label })}
        aria-invalid={!valid}
        onChange={(e) => commit(e.target.value)}
        onBlur={() => setTyping(null)}
      />
      {original !== undefined ? (
        changed ? (
          <button type="button" className="btn ghost sm ic" onClick={() => onChange(original)} aria-label={t("theme.restoreOf", { label })} title={t("theme.restore")}>
            <Icon name="undo" size="s" />
          </button>
        ) : (
          <span style={{ width: 36, flex: "none" }} aria-hidden="true" />
        )
      ) : null}
    </span>
  );
}
