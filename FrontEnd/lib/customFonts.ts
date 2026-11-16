import { serverApiBaseUrl } from "@lib/api";
import { type CustomFontDto, type FontOption, toCustomFontOptions } from "@lib/fontCatalog";
import { SITE_TAGS } from "@lib/siteTags";

/**
 * Fonts uploaded in the theme studio (CustomFonts table + files under uploads/fonts), read server-side with the
 * same tagged one-minute cache as the theme (lib/siteSettings.ts). Any failure returns [] so the site renders with
 * the bundled fonts (this also covers `next build`, where the API is not reachable).
 */
export async function getCustomFonts(): Promise<FontOption[]> {
  try {
    const res = await fetch(`${serverApiBaseUrl}/CustomFonts/public`, {
      next: { revalidate: 60, tags: [SITE_TAGS.customFonts, SITE_TAGS.theme] },
      headers: { Accept: "application/json" },
      signal: AbortSignal.timeout(2500),
    });
    if (!res.ok) return [];
    const json = (await res.json()) as { isSuccess?: boolean; data?: CustomFontDto[] | null };
    return toCustomFontOptions(json?.isSuccess ? json.data : null);
  } catch {
    return [];
  }
}
