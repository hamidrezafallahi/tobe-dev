import { createHash } from "node:crypto";

import { getCustomFonts } from "@lib/customFonts";
import { getActiveTheme } from "@lib/siteSettings";
import { themeToCss } from "@lib/theme";

/**
 * The live palette, fonts and text sizes (plus @font-face rules for the uploaded fonts in use) as a stylesheet, linked from the root layout. Keeping the colours out of the page HTML means
 * static pages never carry a theme baked in at build time or before the last change: every full page load asks
 * for this file (no-cache + ETag, so usually a 304), and the panel swaps it in place after a change
 * (lib/refreshSite.ts). The API read is the tagged, one-minute cached fetch the revalidate route clears.
 */
export async function GET(req: Request) {
  const [theme, customFonts] = await Promise.all([getActiveTheme(), getCustomFonts()]);
  const css = themeToCss(theme, customFonts);
  const etag = `"${createHash("sha1").update(css).digest("base64url")}"`;
  const headers = {
    "Content-Type": "text/css; charset=utf-8",
    "Cache-Control": "no-cache",
    ETag: etag,
  };
  if (req.headers.get("if-none-match") === etag) return new Response(null, { status: 304, headers });
  return new Response(css, { headers });
}
