import { serverApiBaseUrl, siteBaseUrl } from "@lib/api";

async function read<T>(path: string, revalidate: number): Promise<{ status: number; data: T | null }> {
  const res = await fetch(`${serverApiBaseUrl}/${path.replace(/^\/+/, "")}`, {
    next: { revalidate },
    headers: { Accept: "application/json" },
  });
  if (!res.ok) return { status: res.status, data: null };
  const json = (await res.json()) as { isSuccess?: boolean; data?: T };
  return { status: res.status, data: json?.isSuccess === false ? null : (json?.data ?? null) };
}

/**
 * Server-side GET against the API for public (SEO) list pages. Returns null on any failure so the page
 * still renders (the HTML stays crawlable; data fills in on the next revalidation).
 */
export async function serverGet<T>(path: string, revalidate = 120, missingFallback?: T): Promise<T | null> {
  try {
    const { status, data } = await read<T>(path, revalidate);
    // Optional features may be absent on older releases; real outages must still fail closed.
    if (status === 404 && missingFallback !== undefined) return missingFallback;
    if (status >= 500) console.error(`serverGet ${path}: API answered ${status}`);
    return data;
  } catch (err) {
    console.error(`serverGet ${path}: failed`, err);
    return null;
  }
}

/**
 * For a page that shows one record: null means the API said it does not exist, so the page can answer 404.
 * Anything else throws to the error boundary. An API that is down must not tell search engines the page is gone.
 */
export async function serverGetRecord<T>(path: string, revalidate = 120): Promise<T | null> {
  const { status, data } = await read<T>(path, revalidate);
  if (status === 404 || status === 400) return null;
  if (status >= 400) throw new Error(`serverGetRecord ${path}: API answered ${status}`);
  return data;
}

export function absoluteUrl(path: string): string {
  return `${siteBaseUrl}${path.startsWith("/") ? path : `/${path}`}`;
}
