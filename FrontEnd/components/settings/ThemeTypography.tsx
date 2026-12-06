"use client";

import { useEffect, useRef, useState, type CSSProperties } from "react";

import { Pill, Seg, cx } from "@components/ui/kit";
import { useToast } from "@components/ui/overlay";
import {
  FONT_CATEGORIES,
  FONT_OPTIONS,
  fontStack,
  headingFontStack,
  type FontCategory,
  type FontOption,
} from "@lib/fontCatalog";
import { useI18n } from "@lib/i18n/useI18n";
import { refreshSite } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { BODY_PX_RANGE, FONT_WEIGHTS, HEADING_PX_RANGE, bodyTextScale, headingTextScale, type FontWeightLevel, type TextSizeKey } from "@lib/typography";
import { uploadWithProgress } from "@lib/uploadWithProgress";

/** The fonts and text sizes of a theme, as edited in the studio. */
export type ThemeTypographyValue = {
  fontFamily: string;
  headingFontFamily: string;
  bodyTextSize: string;
  bodyTextSizePx: number | null;
  headingTextSize: string;
  headingTextSizePx: number | null;
  /** 100…1000, or null for the weights the site was designed with. */
  bodyFontWeight: FontWeightLevel | null;
  headingFontWeight: FontWeightLevel | null;
};

const SIZES: TextSizeKey[] = ["small", "medium", "large", "custom"];

/** Scoped variables for the live preview: the same variables /theme.css sets on the page. */
export function typographyPreviewStyle(v: ThemeTypographyValue, custom: FontOption[]): CSSProperties {
  return {
    "--f": fontStack(v.fontFamily, custom),
    "--font-heading": headingFontStack(v.headingFontFamily, custom),
    "--text-scale": bodyTextScale(v.bodyTextSize, v.bodyTextSizePx),
    "--heading-scale": headingTextScale(v.headingTextSize, v.headingTextSizePx),
    ...(v.headingFontWeight !== null ? { "--tp-hw": v.headingFontWeight } : {}),
    ...(v.bodyFontWeight !== null ? { fontWeight: v.bodyFontWeight } : {}),
    fontFamily: "var(--f)",
  } as CSSProperties;
}

/** Makes the uploaded fonts usable by the preview (FontFace API, so no inline <style> is needed). */
function useLoadedCustomFonts(custom: FontOption[]) {
  useEffect(() => {
    const added: FontFace[] = [];
    for (const f of custom) {
      if (!f.family || !f.src) continue;
      const face = new FontFace(f.family, `url("${f.src}")`, { display: "swap" });
      document.fonts.add(face);
      added.push(face);
      void face.load().catch(() => undefined);
    }
    return () => added.forEach((face) => document.fonts.delete(face));
  }, [custom]);
}

function AddFontCard({ category, onAdded }: { category: FontCategory; onAdded: () => void }) {
  const { t } = useI18n();
  const toast = useToast();
  const [nameFa, setNameFa] = useState("");
  const [nameEn, setNameEn] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const input = useRef<HTMLInputElement>(null);

  async function upload() {
    if (busy) return;
    if (!file) return setError(t("theme.font.fileRequired"));
    if (!nameFa.trim() && !nameEn.trim()) return setError(t("theme.font.nameRequired"));
    setError(null);
    setBusy(true);
    const form = new FormData();
    form.append("nameFa", nameFa.trim());
    form.append("nameEn", nameEn.trim());
    form.append("category", category);
    form.append("fontFile", file);
    const r = await uploadWithProgress<unknown>("CustomFonts", form, () => undefined).done;
    setBusy(false);
    if (!r.ok) return setError(r.error);
    setNameFa("");
    setNameEn("");
    setFile(null);
    if (input.current) input.current.value = "";
    toast(t("theme.font.uploaded"));
    await refreshSite(SITE_TAGS.customFonts);
    onAdded();
  }

  // The studio is one <form>: Enter in these inputs must not save the theme.
  const noSubmit = (e: React.KeyboardEvent) => {
    if (e.key === "Enter") e.preventDefault();
  };

  return (
    <div className="flex flex-col gap-2" style={{ border: "1px dashed var(--line)", borderRadius: 12, padding: 12, background: "var(--card)" }}>
      <b className="sm">{t("theme.font.add")}</b>
      <span className="xs mut">{t("theme.font.addHint")}</span>
      <input
        ref={input}
        type="file"
        className="inp"
        accept=".woff2,.woff,.ttf,.otf"
        aria-label={t("theme.font.file")}
        onChange={(e) => setFile(e.target.files?.[0] ?? null)}
        onKeyDown={noSubmit}
      />
      <div className="flex items-center gap-2 flex-wrap">
        <input className="inp min-w-0 flex-1" value={nameFa} maxLength={60} placeholder={t("theme.font.nameFa")} aria-label={t("theme.font.nameFa")} onChange={(e) => setNameFa(e.target.value)} onKeyDown={noSubmit} />
        <input className="inp min-w-0 flex-1 ltr" value={nameEn} maxLength={60} placeholder={t("theme.font.nameEn")} aria-label={t("theme.font.nameEn")} onChange={(e) => setNameEn(e.target.value)} onKeyDown={noSubmit} />
      </div>
      {error ? <span className="errmsg">{error}</span> : null}
      <button type="button" className="btn sec sm" disabled={busy} onClick={() => void upload()}>
        {busy ? t("theme.font.uploading") : t("theme.font.upload")}
      </button>
    </div>
  );
}

function FontPicker({
  value,
  onChange,
  custom,
  onAdded,
}: {
  value: string;
  onChange: (key: string) => void;
  custom: FontOption[];
  onAdded: () => void;
}) {
  const { t, locale } = useI18n();
  return (
    <div className="flex flex-col gap-4">
      {FONT_CATEGORIES.map((cat) => {
        const fonts = [...FONT_OPTIONS.filter((f) => f.category === cat), ...custom.filter((f) => f.category === cat)];
        return (
          <div key={cat} className="flex flex-col gap-2">
            <b className="sm">{t(`theme.font.cat.${cat}`)}</b>
            <div className="flex flex-col gap-1">
              {fonts.map((f) => {
                const on = f.key === value;
                return (
                  <button
                    key={f.key}
                    type="button"
                    aria-pressed={on}
                    onClick={() => onChange(f.key)}
                    className="flex items-center justify-between gap-2"
                    style={{
                      padding: "8px 12px",
                      borderRadius: 10,
                      border: `1px solid ${on ? "var(--teal)" : "var(--line)"}`,
                      background: on ? "var(--teal-0)" : "var(--card)",
                    }}
                  >
                    <span className="flex flex-col gap-3" style={{ gap: 0, minWidth: 0 }}>
                      <span style={{ fontFamily: fontStack(f.key, custom), fontSize: 17 }}>{t("theme.font.sample")}</span>
                      <span className="xs mut">{locale === "fa" ? f.fa : f.en}</span>
                    </span>
                    {f.family ? <Pill tone="navy">{t("theme.font.uploadedBadge")}</Pill> : on ? <Pill tone="ok">{t("theme.font.selected")}</Pill> : null}
                  </button>
                );
              })}
              <AddFontCard category={cat} onAdded={onAdded} />
            </div>
          </div>
        );
      })}
    </div>
  );
}

function TextSizePicker({
  label,
  size,
  px,
  range,
  onChange,
}: {
  label: string;
  size: string;
  px: number | null;
  range: { min: number; max: number };
  onChange: (size: string, px: number | null) => void;
}) {
  const { t, num } = useI18n();
  return (
    <div className="flex flex-col gap-2">
      <b className="sm">{label}</b>
      <Seg<TextSizeKey>
        items={SIZES.map((s) => ({ value: s, label: t(`theme.size.${s}`) }))}
        value={(SIZES as string[]).includes(size) ? (size as TextSizeKey) : "medium"}
        onChange={(s) => onChange(s, s === "custom" ? (px ?? Math.round((range.min + range.max) / 2)) : null)}
        label={label}
      />
      {size === "custom" ? (
        <label className="fld" style={{ maxWidth: 220 }}>
          <span className="lbl">{t("theme.size.px")}</span>
          <input
            className={cx("inp", "ltr", px !== null && (px < range.min || px > range.max) && "err")}
            type="number"
            inputMode="numeric"
            min={range.min}
            max={range.max}
            value={px ?? ""}
            onChange={(e) => onChange("custom", e.target.value === "" ? null : Number(e.target.value))}
            onKeyDown={(e) => e.key === "Enter" && e.preventDefault()}
          />
          <span className="hint">{t("theme.size.range", { min: num(range.min), max: num(range.max) })}</span>
        </label>
      ) : null}
    </div>
  );
}

/** Ten weight levels plus «as designed», each chip drawn in its own weight with the chosen font. */
function WeightPicker({
  label,
  value,
  fontFamily,
  onChange,
}: {
  label: string;
  value: FontWeightLevel | null;
  fontFamily: string;
  onChange: (w: FontWeightLevel | null) => void;
}) {
  const { t, num } = useI18n();
  return (
    <div className="flex flex-col gap-2" role="radiogroup" aria-label={label}>
      <b className="sm">{label}</b>
      <div className="chips">
        <button type="button" role="radio" aria-checked={value === null} className={cx("chip", value === null && "on")} onClick={() => onChange(null)}>
          {t("theme.weight.default")}
        </button>
        {FONT_WEIGHTS.map((w) => (
          <button
            key={w}
            type="button"
            role="radio"
            aria-checked={value === w}
            className={cx("chip", value === w && "on")}
            style={{ fontFamily, fontWeight: w }}
            onClick={() => onChange(w)}
            title={t(`theme.weight.w${w}`)}
          >
            {t(`theme.weight.w${w}`)} <span className="c">{num(w)}</span>
          </button>
        ))}
      </div>
    </div>
  );
}

/** Whether the custom pixel sizes are in range (the studio blocks saving otherwise). */
export function typographyValid(v: ThemeTypographyValue): boolean {
  const ok = (size: string, px: number | null, r: { min: number; max: number }) =>
    size !== "custom" || (px !== null && Number.isInteger(px) && px >= r.min && px <= r.max);
  return ok(v.bodyTextSize, v.bodyTextSizePx, BODY_PX_RANGE) && ok(v.headingTextSize, v.headingTextSizePx, HEADING_PX_RANGE);
}

/** «Fonts» (body / headings tabs) and «Text size» sections of the theme studio. */
export default function ThemeTypography({
  value,
  onChange,
  custom,
  onFontsChanged,
}: {
  value: ThemeTypographyValue;
  onChange: (next: ThemeTypographyValue) => void;
  custom: FontOption[];
  onFontsChanged: () => void;
}) {
  const { t, num } = useI18n();
  const [which, setWhich] = useState<"body" | "heading">("body");
  useLoadedCustomFonts(custom);

  return (
    <>
      <section className="card flex flex-col gap-4">
        <div className="flex flex-col gap-3" style={{ gap: 0 }}>
          <b className="h3">{t("theme.font.title")}</b>
          <span className="xs mut">{t("theme.font.hint")}</span>
        </div>
        <Seg<"body" | "heading">
          items={[
            { value: "body", label: t("theme.font.body") },
            { value: "heading", label: t("theme.font.headings") },
          ]}
          value={which}
          onChange={setWhich}
          label={t("theme.font.title")}
        />
        {which === "body" ? (
          <FontPicker value={value.fontFamily} custom={custom} onAdded={onFontsChanged} onChange={(k) => onChange({ ...value, fontFamily: k })} />
        ) : (
          <FontPicker value={value.headingFontFamily} custom={custom} onAdded={onFontsChanged} onChange={(k) => onChange({ ...value, headingFontFamily: k })} />
        )}
      </section>

      <section className="card flex flex-col gap-4">
        <div className="flex flex-col gap-3" style={{ gap: 0 }}>
          <b className="h3">{t("theme.size.title")}</b>
          <span className="xs mut">{t("theme.size.hint")}</span>
        </div>
        <TextSizePicker
          label={t("theme.size.body")}
          size={value.bodyTextSize}
          px={value.bodyTextSizePx}
          range={BODY_PX_RANGE}
          onChange={(s, px) => onChange({ ...value, bodyTextSize: s, bodyTextSizePx: px })}
        />
        <TextSizePicker
          label={t("theme.size.headings")}
          size={value.headingTextSize}
          px={value.headingTextSizePx}
          range={HEADING_PX_RANGE}
          onChange={(s, px) => onChange({ ...value, headingTextSize: s, headingTextSizePx: px })}
        />
        <span className="xs mut">{t("theme.size.scaleNote", { body: num(bodyTextScale(value.bodyTextSize, value.bodyTextSizePx)), heading: num(headingTextScale(value.headingTextSize, value.headingTextSizePx)) })}</span>
      </section>

      <section className="card flex flex-col gap-4">
        <div className="flex flex-col gap-3" style={{ gap: 0 }}>
          <b className="h3">{t("theme.weight.title")}</b>
          <span className="xs mut">{t("theme.weight.hint")}</span>
        </div>
        <WeightPicker
          label={t("theme.weight.body")}
          value={value.bodyFontWeight}
          fontFamily={fontStack(value.fontFamily, custom)}
          onChange={(w) => onChange({ ...value, bodyFontWeight: w })}
        />
        <WeightPicker
          label={t("theme.weight.headings")}
          value={value.headingFontWeight}
          fontFamily={headingFontStack(value.headingFontFamily, custom)}
          onChange={(w) => onChange({ ...value, headingFontWeight: w })}
        />
        <span className="xs mut">{t("theme.weight.note")}</span>
      </section>
    </>
  );
}
