"use client";

import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";

import ColorField from "@components/settings/ColorField";
import ThemePreview from "@components/settings/ThemePreview";
import ThemeTypography, { type ThemeTypographyValue, typographyPreviewStyle, typographyValid } from "@components/settings/ThemeTypography";
import { Chips, Field, PageHead, Pill, Seg, cx } from "@components/ui/kit";
import { toCustomFontOptions, type CustomFontDto } from "@lib/fontCatalog";
import { useToast } from "@components/ui/overlay";
import { useI18n } from "@lib/i18n/useI18n";
import { refreshSite, reloadThemeStylesheet } from "@lib/refreshSite";
import { SITE_TAGS } from "@lib/siteTags";
import { COLOR_GROUPS, DEFAULT_TYPOGRAPHY, colorHelpKey, colorLabelKey, CONTRAST_CHECKS, contrastRatio, PRESETS, samePalette } from "@lib/theme";
import { useAction, useApi } from "@lib/useApi";
import type { ThemeColorKey, ThemePalette } from "@models/siteContent";

const BASE = "/dashboard/theme-settings";

const sameTypography = (a: ThemeTypographyValue, b: ThemeTypographyValue) =>
  (Object.keys(a) as Array<keyof ThemeTypographyValue>).every((k) => a[k] === b[k]);
const NAME_MAX = 100;

/**
 * Theme editor: colours grouped as brand / page & text / status, a live miniature of the site (desktop or
 * mobile width) that outlines where the pointed colour is used, and WCAG checks of the pairs the site renders.
 */
export default function ThemeStudio({
  id,
  isActive = false,
  initialName,
  initialPalette,
  initialTypography = DEFAULT_TYPOGRAPHY,
}: {
  /** Present when editing an existing theme. */
  id?: number;
  isActive?: boolean;
  initialName: string;
  initialPalette: ThemePalette;
  initialTypography?: ThemeTypographyValue;
}) {
  const { t, num } = useI18n();
  const router = useRouter();
  const { run, busy } = useAction();
  const toast = useToast();
  const [name, setName] = useState(initialName);
  const [palette, setPalette] = useState<ThemePalette>(initialPalette);
  const [typography, setTypography] = useState<ThemeTypographyValue>(initialTypography);
  const fonts = useApi<CustomFontDto[]>("CustomFonts/public", { id: "custom-fonts", fresh: true });
  const customFonts = useMemo(() => toCustomFontOptions(fonts.data), [fonts.data]);
  const [focus, setFocus] = useState<ThemeColorKey | null>(null);
  const [device, setDevice] = useState<"desktop" | "mobile">("desktop");
  const [tab, setTab] = useState<"colors" | "preview">("colors");
  const [nameError, setNameError] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);
  const leaving = useRef(false);

  const dirty = name !== initialName || !samePalette(palette, initialPalette) || !sameTypography(typography, initialTypography);
  const preset = PRESETS.find((p) => samePalette(p.palette, palette))?.id ?? "";
  const checks = useMemo(
    () =>
      CONTRAST_CHECKS.map((c) => {
        const fg = c.fg(palette);
        const bg = palette[c.bg];
        const ratio = contrastRatio(fg, bg);
        return { ...c, fgHex: fg, bgHex: bg, ratio, ok: ratio >= c.min };
      }),
    [palette]
  );
  const passed = checks.filter((c) => c.ok).length;

  // Unsaved colours are easy to lose with a stray click on the sidebar.
  useEffect(() => {
    if (!dirty) return;
    const warn = (e: BeforeUnloadEvent) => {
      if (!leaving.current) e.preventDefault();
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  // Ctrl/⌘ + S saves.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "s") {
        e.preventDefault();
        formRef.current?.requestSubmit();
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  function reset() {
    setName(initialName);
    setPalette(initialPalette);
    setTypography(initialTypography);
    setNameError(false);
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (busy) return;
    if (!name.trim()) {
      setNameError(true);
      setTab("colors");
      return;
    }
    if (!typographyValid(typography)) {
      setTab("colors");
      toast(t("theme.size.invalid"), true);
      return;
    }
    // The API reads a missing weight as "unchanged"; 0 puts it back to the designed weights.
    const body = {
      ...(id ? { id } : {}),
      name: name.trim(),
      ...palette,
      ...typography,
      bodyFontWeight: typography.bodyFontWeight ?? 0,
      headingFontWeight: typography.headingFontWeight ?? 0,
    };
    const r = await run("ThemeSettings", id ? "PUT" : "POST", body, id ? (isActive ? t("theme.savedActive") : t("theme.saved")) : t("theme.created"));
    if (!r.ok) return;
    leaving.current = true;
    if (isActive) {
      await refreshSite(SITE_TAGS.theme);
      await reloadThemeStylesheet();
    }
    router.push(BASE);
  }

  const colorsPane = (
    <div className={cx("flex flex-col gap-6", tab !== "colors" && "d-only")}>
      <div className="card flex flex-col gap-4">
        <Field label={t("theme.name")} error={nameError ? t("theme.nameRequired") : null} hint={t("theme.nameHint")}>
          <input
            className={cx("inp", nameError && "err")}
            value={name}
            maxLength={NAME_MAX}
            placeholder={t("theme.namePh")}
            onChange={(e) => {
              setName(e.target.value);
              if (e.target.value.trim()) setNameError(false);
            }}
          />
        </Field>
        <div className="flex flex-col gap-2">
          <span className="lbl">{t("theme.start")}</span>
          <Chips<string>
            items={PRESETS.map((p) => ({
              value: p.id,
              label: (
                <span className="flex items-center gap-3" style={{ gap: 6 }}>
                  <span className="flex items-center gap-3" style={{ gap: 2 }} aria-hidden="true">
                    {(["primaryColor", "surfaceColor", "secondaryColor"] as const).map((k) => (
                      <span key={k} className="swatch" style={{ width: 12, height: 12, background: p.palette[k], boxShadow: "0 0 0 1px rgba(11,35,64,.2) inset" }} />
                    ))}
                  </span>
                  {t(p.label)}
                </span>
              ),
            }))}
            value={preset}
            onChange={(v) => {
              const p = PRESETS.find((x) => x.id === v);
              if (p) setPalette({ ...p.palette });
            }}
            label={t("theme.presets")}
          />
          <span className="hint">{t("theme.presetHint")}</span>
        </div>
      </div>

      {COLOR_GROUPS.map((g) => (
        <section key={g.id} className="card flex flex-col gap-2">
          <div className="flex flex-col gap-3" style={{ gap: 0 }}>
            <b className="h3">
              <span className="lat faint" style={{ fontWeight: 500 }}>
                {num(g.index)}
              </span>{" "}
              {t(`theme.group.${g.id}.title`)}
            </b>
            <span className="xs mut">{t(`theme.group.${g.id}.hint`)}</span>
          </div>
          <div>
            {g.keys.map((k) => (
              <div key={k} className="crow" onMouseEnter={() => setFocus(k)} onMouseLeave={() => setFocus(null)} onFocus={() => setFocus(k)} onBlur={() => setFocus(null)}>
                <div className="flex flex-col gap-3 min-w-0 flex-1" style={{ gap: 0, minWidth: 0 }}>
                  <b className="sm">
                    {t(colorLabelKey(k))}
                    {palette[k] !== initialPalette[k] ? (
                      <span className="xs mut" style={{ fontWeight: 500 }}>
                        {t("theme.changed")}
                      </span>
                    ) : null}
                  </b>
                  <span className="xs mut">{t(colorHelpKey(k))}</span>
                </div>
                <ColorField label={t(colorLabelKey(k))} value={palette[k]} original={initialPalette[k]} onChange={(v) => setPalette((p) => ({ ...p, [k]: v }))} />
              </div>
            ))}
          </div>
        </section>
      ))}

      <ThemeTypography value={typography} onChange={setTypography} custom={customFonts} onFontsChanged={() => void fonts.refetch()} />

      <section className="card flex flex-col gap-2">
        <div className="flex items-center justify-between flex-wrap gap-2">
          <div className="flex flex-col gap-3" style={{ gap: 0 }}>
            <b className="h3">
              <span className="lat faint" style={{ fontWeight: 500 }}>
                {num(COLOR_GROUPS.length + 1)}
              </span>{" "}
              {t("theme.legibility")}
            </b>
            <span className="xs mut">{t("theme.legibilityHint")}</span>
          </div>
          <Pill tone={passed === checks.length ? "ok" : "warn"}>
            {t("theme.passedOf", { passed, total: checks.length })}
          </Pill>
        </div>
        <div>
          {checks.map((c) => (
            <div key={c.id} className="crow" onMouseEnter={() => setFocus(c.bg)} onMouseLeave={() => setFocus(null)}>
              <span
                aria-hidden="true"
                style={{ width: 36, height: 36, borderRadius: 9, display: "grid", placeItems: "center", background: c.bgHex, color: c.fgHex, fontWeight: 800, boxShadow: "0 0 0 1px rgba(11,35,64,.1) inset", flex: "none" }}
              >
                {t("theme.sample")}
              </span>
              <span className="sm min-w-0 flex-1">{t(c.label)}</span>
              <span className="xs mut tabular-nums" style={{ whiteSpace: "nowrap" }}>
                {t("theme.ratio", { ratio: Math.round(c.ratio * 10) / 10, min: c.min })}
              </span>
              <Pill tone={c.ok ? "ok" : "bad"}>{c.ok ? t("theme.pass") : t("theme.weak")}</Pill>
            </div>
          ))}
        </div>
      </section>
    </div>
  );

  const previewPane = (
    <div data-sticky-aside className={cx("flex flex-col gap-2 sm:sticky sm:top-24", tab !== "preview" && "d-only")}>
      <div className="flex items-center gap-3 justify-between">
        <span className="sm mut">{t("theme.livePreview")}</span>
        <Seg<"desktop" | "mobile">
          items={[
            { value: "desktop", label: t("theme.desktop") },
            { value: "mobile", label: t("theme.mobile") },
          ]}
          value={device}
          onChange={setDevice}
          label={t("theme.previewSize")}
        />
      </div>
      <div className="card" style={{ padding: 0, overflow: "hidden" }}>
        <div className="devbar">
          <span>tobe.ir</span>
          <span>{device === "desktop" ? "1440" : "390"}</span>
        </div>
        <div style={{ padding: 14, background: "var(--paper)", ...typographyPreviewStyle(typography, customFonts) }}>
          <ThemePreview palette={palette} mobile={device === "mobile"} focus={focus} />
          <div className="flex flex-col gap-1" style={{ marginTop: 12 }}>
            <h2 className="h2" style={{ fontWeight: "var(--tp-hw, 750)" }}>{t("theme.size.sampleHeading")}</h2>
            <p>{t("theme.size.sampleBody")}</p>
          </div>
        </div>
      </div>
      <p className="xs mut">{t("theme.pointHint")}</p>
    </div>
  );

  return (
    <form ref={formRef} onSubmit={(e) => void save(e)} noValidate className="flex flex-col gap-3" style={{ gap: 24 }}>
      <PageHead
        title={id && initialName ? initialName : t("theme.new")}
        sub={t("theme.studioSub")}
        crumbs={[[t("theme.siteTheme"), BASE], [id ? t("theme.editTheme") : t("theme.new")]]}
        actions={
          <>
            {isActive ? (
              <Pill tone="ok" dot>
                {t("theme.onSite")}
              </Pill>
            ) : null}
            <button type="button" className="btn sec" onClick={() => router.push(BASE)}>
              {t("theme.back")}
            </button>
          </>
        }
      />
      <div className="tm-only">
        <Seg<"colors" | "preview">
          items={[
            { value: "colors", label: t("theme.colors") },
            { value: "preview", label: t("theme.preview") },
          ]}
          value={tab}
          onChange={setTab}
          label={t("theme.colorsOrPreview")}
          stretch
        />
      </div>
      <div className="studio">
        {previewPane}
        {colorsPane}
      </div>
      <div className="savebar">
        <span className="flex items-center gap-2 sm mut min-w-0 flex-1">
          <span style={{ width: 8, height: 8, borderRadius: "50%", background: dirty ? "var(--warn)" : "var(--line)" }} aria-hidden="true" />
          {dirty ? t("theme.unsaved") : t("theme.noChanges")}
        </span>
        <button type="button" className="btn sec" onClick={reset} disabled={!dirty || busy}>
          {t("theme.reset")}
        </button>
        <button type="submit" className="btn pri" disabled={busy} title={t("theme.saveShortcut")}>
          {busy ? t("theme.saving") : t("theme.save")}
        </button>
      </div>
    </form>
  );
}
