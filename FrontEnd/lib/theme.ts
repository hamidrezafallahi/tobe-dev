import type { CSSProperties } from "react";

import {
  customFontFaceCss,
  DEFAULT_FONT_KEY,
  DEFAULT_HEADING_FONT_KEY,
  findFont,
  type FontOption,
  fontStack,
  headingFontStack,
} from "@lib/fontCatalog";
import type { MessageKey } from "@lib/i18n/messages";
import type { ThemeTypographyValue } from "@components/settings/ThemeTypography";
import { HEADING_SELECTOR, bodyTextScale, fontWeightOf, headingTextScale } from "@lib/typography";
import { THEME_COLOR_KEYS, type ThemeColorKey, type ThemePalette } from "@models/siteContent";

/**
 * Site theme model. A ThemeSetting row (13 colours, same columns as luca) is mapped onto the tobe.css tokens;
 * shades the stylesheet derives by hand (hover teal, tints, faint text…) are computed here from the base colour.
 */

export const HEX = /^#[0-9a-fA-F]{6}$/;

/** The palette tobe.css ships with (also the seeded default theme). */
export const DEFAULT_PALETTE: ThemePalette = {
  primaryColor: "#0e7a70",
  secondaryColor: "#0b2340",
  highlightColor: "#3cc0af",
  neutralColor: "#f4f6f6",
  successColor: "#067647",
  errorColor: "#b42318",
  warningColor: "#a04a05",
  infoColor: "#16395f",
  surfaceColor: "#ffffff",
  surfaceMutedColor: "#e8eeef",
  borderColor: "#dae2e4",
  textColor: "#13202c",
  textMutedColor: "#526372",
};

/** Starting points in the editor. All keep light surfaces: the stylesheet is designed for a light page. */
export const PRESETS: Array<{ id: string; label: MessageKey; palette: ThemePalette }> = [
  { id: "tobe", label: "theme.preset.tobe", palette: DEFAULT_PALETTE },
  {
    // The 2b landing prototype: Main #03439c, Dark #022a66, Text #1f2937, Page #f8fafc, Border #dbe4f0.
    id: "2b",
    label: "theme.preset.2b",
    palette: {
      primaryColor: "#03439c",
      secondaryColor: "#022a66",
      highlightColor: "#5b9cf5",
      neutralColor: "#f8fafc",
      successColor: "#067647",
      errorColor: "#b42318",
      warningColor: "#a04a05",
      infoColor: "#1d4f91",
      surfaceColor: "#ffffff",
      surfaceMutedColor: "#eaf0f8",
      borderColor: "#dbe4f0",
      textColor: "#1f2937",
      textMutedColor: "#556274",
    },
  },
  {
    id: "ocean",
    label: "theme.preset.ocean",
    palette: {
      primaryColor: "#1f6aa5",
      secondaryColor: "#0e2a47",
      highlightColor: "#5db7e8",
      neutralColor: "#f3f6f9",
      successColor: "#126b43",
      errorColor: "#b42318",
      warningColor: "#9a5000",
      infoColor: "#2a4d7c",
      surfaceColor: "#ffffff",
      surfaceMutedColor: "#e6edf3",
      borderColor: "#d6e0e8",
      textColor: "#14212e",
      textMutedColor: "#4f6170",
    },
  },
  {
    id: "warm",
    label: "theme.preset.warm",
    palette: {
      primaryColor: "#a8492a",
      secondaryColor: "#2a1b14",
      highlightColor: "#e59a62",
      neutralColor: "#f7f4f1",
      successColor: "#2e7346",
      errorColor: "#b42318",
      warningColor: "#94560b",
      infoColor: "#36557a",
      surfaceColor: "#ffffff",
      surfaceMutedColor: "#efe8e2",
      borderColor: "#e3dad2",
      textColor: "#231915",
      textMutedColor: "#66574d",
    },
  },
];

/** A colour group of the editor; its title and hint are theme.group.<id>.title / .hint. */
export type ColorGroup = { id: "brand" | "page" | "status"; index: number; keys: ThemeColorKey[] };

export const COLOR_GROUPS: ColorGroup[] = [
  { id: "brand", index: 1, keys: ["primaryColor", "secondaryColor", "highlightColor"] },
  { id: "page", index: 2, keys: ["neutralColor", "surfaceColor", "surfaceMutedColor", "borderColor", "textColor", "textMutedColor"] },
  { id: "status", index: 3, keys: ["successColor", "errorColor", "warningColor", "infoColor"] },
];

/** Label and help keys of a colour (theme.color.<key>.label / .help). */
export const colorLabelKey = (k: ThemeColorKey) => `theme.color.${k}.label` as const satisfies MessageKey;
export const colorHelpKey = (k: ThemeColorKey) => `theme.color.${k}.help` as const satisfies MessageKey;

// ===== colour maths =====

function rgb(hex: string): [number, number, number] {
  const n = parseInt(hex.slice(1), 16);
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}

/** `weight` of `a` mixed with the rest of `b` (sRGB), as #rrggbb. */
export function mix(a: string, b: string, weight: number): string {
  const [x, y] = [rgb(a), rgb(b)];
  return `#${x.map((v, i) => Math.round(v * weight + y[i] * (1 - weight)).toString(16).padStart(2, "0")).join("")}`;
}

function channel(v: number) {
  const s = v / 255;
  return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
}

export function luminance(hex: string) {
  const [r, g, b] = rgb(hex);
  return 0.2126 * channel(r) + 0.7152 * channel(g) + 0.0722 * channel(b);
}

/** WCAG 2.1 contrast ratio (1–21). */
export function contrastRatio(a: string, b: string) {
  if (!HEX.test(a) || !HEX.test(b)) return 1;
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

/** Links and eyebrows use a darker primary (the stylesheet's --teal-7). */
export const linkColorOf = (p: ThemePalette) => mix(p.primaryColor, "#000000", 0.78);

/** Pairs the site actually renders; `min` is WCAG AA for body text. */
export const CONTRAST_CHECKS: Array<{ id: string; label: MessageKey; fg: (p: ThemePalette) => string; bg: ThemeColorKey; min: number }> = [
  { id: "body", label: "theme.check.body", fg: (p) => p.textColor, bg: "surfaceColor", min: 4.5 },
  { id: "muted", label: "theme.check.muted", fg: (p) => p.textMutedColor, bg: "surfaceColor", min: 4.5 },
  { id: "paper", label: "theme.check.paper", fg: (p) => p.textColor, bg: "neutralColor", min: 4.5 },
  { id: "button", label: "theme.check.button", fg: () => "#ffffff", bg: "primaryColor", min: 4.5 },
  { id: "ink", label: "theme.check.ink", fg: () => "#ffffff", bg: "secondaryColor", min: 4.5 },
  { id: "link", label: "theme.check.link", fg: linkColorOf, bg: "surfaceColor", min: 4.5 },
  { id: "error", label: "theme.check.error", fg: (p) => p.errorColor, bg: "surfaceColor", min: 4.5 },
];

// ===== palette → tobe.css tokens =====

type TokenGroup = { deps: ThemeColorKey[]; tokens: (p: ThemePalette) => Array<[string, string]> };

const TOKEN_GROUPS: TokenGroup[] = [
  {
    deps: ["primaryColor", "surfaceColor"],
    tokens: (p) => {
      const dark = linkColorOf(p);
      return [
        ["--teal", p.primaryColor],
        ["--teal-7", dark],
        ["--teal-1", mix(p.primaryColor, p.surfaceColor, 0.14)],
        ["--teal-0", mix(p.primaryColor, p.surfaceColor, 0.07)],
        ["--lvA-bg", mix(p.primaryColor, p.surfaceColor, 0.16)],
        ["--lvA-fg", dark],
        ["--lvP-bg", mix(p.primaryColor, p.surfaceColor, 0.07)],
        ["--lvP-fg", dark],
        ["--ph-a", mix(p.primaryColor, p.surfaceColor, 0.12)],
      ];
    },
  },
  { deps: ["secondaryColor"], tokens: (p) => [["--ink", p.secondaryColor], ["--foot", p.secondaryColor], ["--hero-panel", p.secondaryColor]] },
  { deps: ["highlightColor", "surfaceColor"], tokens: (p) => [["--teal-l", p.highlightColor], ["--hl", mix(p.highlightColor, p.surfaceColor, 0.35)]] },
  { deps: ["neutralColor"], tokens: (p) => [["--paper", p.neutralColor]] },
  { deps: ["surfaceColor"], tokens: (p) => [["--card", p.surfaceColor]] },
  { deps: ["surfaceMutedColor"], tokens: (p) => [["--line-2", p.surfaceMutedColor]] },
  { deps: ["borderColor"], tokens: (p) => [["--line", p.borderColor]] },
  { deps: ["textColor"], tokens: (p) => [["--text", p.textColor]] },
  { deps: ["textMutedColor", "surfaceColor"], tokens: (p) => [["--muted", p.textMutedColor], ["--faint", mix(p.textMutedColor, p.surfaceColor, 0.62)]] },
  { deps: ["successColor", "surfaceColor"], tokens: (p) => [["--ok", p.successColor], ["--ok-1", mix(p.successColor, p.surfaceColor, 0.14)]] },
  { deps: ["errorColor", "surfaceColor"], tokens: (p) => [["--bad", p.errorColor], ["--bad-1", mix(p.errorColor, p.surfaceColor, 0.1)]] },
  { deps: ["warningColor", "surfaceColor"], tokens: (p) => [["--warn", p.warningColor], ["--warn-1", mix(p.warningColor, p.surfaceColor, 0.14)]] },
  {
    deps: ["infoColor", "surfaceColor"],
    tokens: (p) => [
      ["--navy", p.infoColor],
      ["--navy-1", mix(p.infoColor, p.surfaceColor, 0.12)],
      ["--navy-2", mix(p.infoColor, "#ffffff", 0.78)],
      ["--lvB-bg", mix(p.infoColor, p.surfaceColor, 0.14)],
      ["--lvB-fg", p.infoColor],
      ["--lvC-bg", p.infoColor],
      ["--ph-b", mix(p.infoColor, p.surfaceColor, 0.1)],
    ],
  },
];

/** Normalizes an API row into a palette; anything that is not #rrggbb falls back to the default colour. */
export function toPalette(row: Partial<Record<ThemeColorKey, unknown>> | null | undefined): ThemePalette {
  const palette = { ...DEFAULT_PALETTE };
  for (const key of THEME_COLOR_KEYS) {
    const value = row?.[key];
    if (typeof value === "string" && HEX.test(value)) palette[key] = value.toLowerCase();
  }
  return palette;
}

/** Typography of a theme row (fonts and text sizes); every field is optional so old rows still work. */
export type ThemeTypographyRow = {
  fontFamily?: unknown;
  headingFontFamily?: unknown;
  bodyTextSize?: unknown;
  bodyTextSizePx?: unknown;
  headingTextSize?: unknown;
  headingTextSizePx?: unknown;
  bodyFontWeight?: unknown;
  headingFontWeight?: unknown;
};

/** Studio defaults: the fonts and sizes the site has always had. */
export const DEFAULT_TYPOGRAPHY: ThemeTypographyValue = {
  fontFamily: DEFAULT_FONT_KEY,
  headingFontFamily: DEFAULT_HEADING_FONT_KEY,
  bodyTextSize: "medium",
  bodyTextSizePx: null,
  headingTextSize: "medium",
  headingTextSizePx: null,
  bodyFontWeight: null,
  headingFontWeight: null,
};

/** Typography of an API row for the studio; missing fields (older API) fall back to the defaults. */
export function toTypography(row: ThemeTypographyRow | null | undefined): ThemeTypographyValue {
  const d = DEFAULT_TYPOGRAPHY;
  return {
    fontFamily: str(row?.fontFamily) ?? d.fontFamily,
    headingFontFamily: str(row?.headingFontFamily) ?? d.headingFontFamily,
    bodyTextSize: str(row?.bodyTextSize) ?? d.bodyTextSize,
    bodyTextSizePx: num(row?.bodyTextSizePx),
    headingTextSize: str(row?.headingTextSize) ?? d.headingTextSize,
    headingTextSizePx: num(row?.headingTextSizePx),
    bodyFontWeight: fontWeightOf(row?.bodyFontWeight),
    headingFontWeight: fontWeightOf(row?.headingFontWeight),
  };
}

const str = (v: unknown) => (typeof v === "string" ? v : null);
const num = (v: unknown) => (typeof v === "number" && Number.isFinite(v) ? v : null);

/**
 * CSS for the active theme. Only token groups whose colours differ from the stylesheet are written, so the
 * default theme leaves tobe.css untouched. Values are re-validated: colours as hex, fonts against the catalog (or
 * the uploaded fonts the API listed and toCustomFontOptions validated) and sizes as numbers, so nothing but those
 * reaches the stylesheet. The doubled :root selector wins over tobe.css regardless of stylesheet order.
 * Fonts at their default (Vazirmatn) and sizes at 1 are omitted: the stylesheet then looks as it always did.
 */
export function themeToCss(
  row: (Partial<Record<ThemeColorKey, unknown>> & ThemeTypographyRow) | null | undefined,
  customFonts: FontOption[] = []
): string {
  if (!row) return "";
  const p = toPalette(row);
  const pairs = TOKEN_GROUPS.filter((g) => g.deps.some((k) => p[k] !== DEFAULT_PALETTE[k])).flatMap((g) => g.tokens(p));
  const vars = pairs.filter(([, v]) => HEX.test(v)).map(([k, v]) => `${k}:${v}`);

  const bodyKey = str(row.fontFamily);
  const headingKey = str(row.headingFontFamily);
  const bodyFont = findFont(bodyKey, customFonts);
  const headingFont = findFont(headingKey, customFonts);
  if (bodyFont && bodyFont.key !== DEFAULT_FONT_KEY) vars.push(`--font-body:${fontStack(bodyFont.key, customFonts)}`);
  // Headings get their own stack whenever either font differs from the default: without it they would follow
  // --f, i.e. the body font, and a heading font left at Vazirmatn would silently change with the body font.
  const bodyCustomized = Boolean(bodyFont && bodyFont.key !== DEFAULT_FONT_KEY);
  if (headingFont && (headingFont.key !== DEFAULT_HEADING_FONT_KEY || bodyCustomized)) {
    vars.push(`--font-heading:${headingFontStack(headingFont.key, customFonts)}`);
  } else if (!headingFont && bodyCustomized) {
    vars.push(`--font-heading:${headingFontStack(DEFAULT_HEADING_FONT_KEY, customFonts)}`);
  }

  const bodyPx = num(row.bodyTextSizePx);
  const headingPx = num(row.headingTextSizePx);
  const textScale = bodyTextScale(str(row.bodyTextSize), bodyPx);
  const headingScale = headingTextScale(str(row.headingTextSize), headingPx);
  if (textScale !== 1) vars.push(`--text-scale:${textScale}`);
  if (headingScale !== 1) vars.push(`--heading-scale:${headingScale}`);

  // Only the uploaded fonts this theme uses are declared, so no other file is fetched.
  const faces = customFontFaceCss([bodyFont, headingFont].filter((f, i, all): f is FontOption => Boolean(f?.family) && all.indexOf(f) === i));
  // Weights: body text inherits from <body>; headings override the weight each heading class sets (800, 750…).
  // :root:root plus a class in :is() outranks .h1, .shead h2, .prose h2 and the like.
  const rules: string[] = [];
  const bodyWeight = fontWeightOf(row.bodyFontWeight);
  const headingWeight = fontWeightOf(row.headingFontWeight);
  if (bodyWeight !== null) rules.push(`:root:root body{font-weight:${bodyWeight}}`);
  if (headingWeight !== null) rules.push(`:root:root ${HEADING_SELECTOR}{font-weight:${headingWeight}}`);

  return `${faces}${vars.length ? `:root:root{${vars.join(";")}}` : ""}${rules.join("")}`;
}

const PREVIEW_VAR: Record<ThemeColorKey, string> = {
  primaryColor: "--tp",
  secondaryColor: "--ts",
  highlightColor: "--th",
  neutralColor: "--tn",
  surfaceColor: "--tc",
  surfaceMutedColor: "--tm",
  borderColor: "--tb",
  textColor: "--tt",
  textMutedColor: "--tx",
  successColor: "--tok",
  errorColor: "--ter",
  warningColor: "--twa",
  infoColor: "--tin",
};

/** Scoped variables for the theme preview, so it never repaints the panel around it. */
export function previewVars(p: ThemePalette): CSSProperties {
  const vars: Record<string, string> = {};
  for (const key of THEME_COLOR_KEYS) vars[PREVIEW_VAR[key]] = p[key];
  return vars as CSSProperties;
}

export function pickPalette(source: ThemePalette): ThemePalette {
  const palette = {} as ThemePalette;
  for (const key of THEME_COLOR_KEYS) palette[key] = source[key];
  return palette;
}

export const samePalette = (a: ThemePalette, b: ThemePalette) => THEME_COLOR_KEYS.every((k) => a[k].toLowerCase() === b[k].toLowerCase());
