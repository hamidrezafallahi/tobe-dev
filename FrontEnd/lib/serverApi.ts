import { serverApiBaseUrl, siteBaseUrl } from "@lib/api";

/**
 * Server-side GET against the API for public (SEO) pages. Returns null on any failure so the page
 * still renders (the HTML stays crawlable; data fills in on the next revalidation).
 */
export async function serverGet<T>(path: string, revalidate = 120): Promise<T | null> {
  try {
    const res = await fetch(`${serverApiBaseUrl}/${path.replace(/^\/+/, "")}`, {
      next: { revalidate },
      headers: { Accept: "application/json" },
    });
    if (!res.ok) return null;
    const json = (await res.json()) as { isSuccess?: boolean; data?: T };
    return json?.isSuccess === false ? null : (json?.data ?? null);
  } catch {
    return null;
  }
}

export function absoluteUrl(path: string): string {
  return `${siteBaseUrl}${path.startsWith("/") ? path : `/${path}`}`;
}
