/**
 * Text sizes the admin picks in «تم سایت»: three presets or an exact pixel size, for
 * body text and for headings separately. Mirrors ThemeTextSizes in
 * BackEnd/Domain/Entities/ThemeSetting.cs (keys and pixel ranges).
 *
 * They become two CSS multipliers on :root: --text-scale (body) and --heading-scale
 * (headings). postcss/font-scale.cjs multiplies every fixed font-size by --text-scale,
 * and globals.css points --text-scale at --heading-scale inside headings.
 */
export type TextSizeKey = 'small' | 'medium' | 'large' | 'custom';

export const TEXT_SIZE_KEYS: TextSizeKey[] = ['small', 'medium', 'large', 'custom'];

/** Body text at «medium»: tobe.css sets the body to 15px. */
export const BODY_BASE_PX = 15;
/** H1 size at «medium» (.h1 in tobe.css is 30px). */
export const HEADING_BASE_PX = 30;

export const BODY_PX_RANGE = { min: 12, max: 24 } as const;
export const HEADING_PX_RANGE = { min: 20, max: 80 } as const;

const BODY_PRESETS: Record<Exclude<TextSizeKey, 'custom'>, number> = {
  small: 0.875,
  medium: 1,
  large: 1.125,
};

const HEADING_PRESETS: Record<Exclude<TextSizeKey, 'custom'>, number> = {
  small: 0.85,
  medium: 1,
  large: 1.15,
};

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));

function scaleOf(
  size: string | null | undefined,
  px: number | null | undefined,
  presets: Record<Exclude<TextSizeKey, 'custom'>, number>,
  base: number,
  range: { min: number; max: number },
): number {
  if (size === 'custom' && typeof px === 'number' && Number.isFinite(px)) {
    return Math.round((clamp(px, range.min, range.max) / base) * 1000) / 1000;
  }
  return presets[size as keyof typeof presets] ?? 1;
}

/** Multiplier for body text (1 = the site as designed). */
export const bodyTextScale = (size?: string | null, px?: number | null) =>
  scaleOf(size, px, BODY_PRESETS, BODY_BASE_PX, BODY_PX_RANGE);

/** Multiplier for headings (1 = the site as designed). */
export const headingTextScale = (size?: string | null, px?: number | null) =>
  scaleOf(size, px, HEADING_PRESETS, HEADING_BASE_PX, HEADING_PX_RANGE);

/**
 * Everything the site treats as a heading (font, size scale and weight from the theme). Keep in sync with the
 * heading rules in app/tobe.css and app/globals.css. .tp-h is the heading of the theme studio's preview.
 */
export const HEADING_SELECTOR = ":is(h1,h2,h3,h4,h5,h6,.h-xl,.h1,.h2,.h3,.h4,.tp-h)";

/** Ten weight levels the admin can pick (CSS font-weight); mirrors ThemeFontWeights in ThemeSetting.cs. */
export const FONT_WEIGHTS = [100, 200, 300, 400, 500, 600, 700, 800, 900, 1000] as const;
export type FontWeightLevel = (typeof FONT_WEIGHTS)[number];

/** A stored weight, or null when it is missing or not one of the ten levels (= the site's own weights). */
export function fontWeightOf(value: unknown): FontWeightLevel | null {
  return typeof value === "number" && (FONT_WEIGHTS as readonly number[]).includes(value) ? (value as FontWeightLevel) : null;
}
