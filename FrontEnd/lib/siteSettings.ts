import { serverApiBaseUrl } from "@lib/api";
import { SITE_TAGS } from "@lib/siteTags";
import type { AnnouncementBar, Faq, PagedList, ThemeSetting } from "@models/siteContent";

/**
 * Server-side reads of panel-managed site data. Cached for a minute and tagged, so a save in the panel can
 * refresh the site at once (app/auth/revalidate). Any failure returns null: the page still renders with the
 * stylesheet defaults (this also covers `next build`, where the API is not reachable).
 */
async function getPublic<T>(path: string, tag: string): Promise<T | null> {
  try {
    const res = await fetch(`${serverApiBaseUrl}/${path}`, {
      next: { revalidate: 60, tags: [tag] },
      headers: { Accept: "application/json" },
      signal: AbortSignal.timeout(2500),
    });
    if (!res.ok) return null;
    const json = (await res.json()) as { isSuccess?: boolean; data?: T | null };
    return json?.isSuccess ? (json.data ?? null) : null;
  } catch {
    return null;
  }
}

/** The live palette; null when none is active (tobe.css defaults apply). */
export function getActiveTheme(): Promise<ThemeSetting | null> {
  return getPublic<ThemeSetting>("ThemeSettings/active", SITE_TAGS.theme);
}

/** The bar scheduled for "now" (the API evaluates the window), or null. */
export function getCurrentAnnouncement(): Promise<AnnouncementBar | null> {
  return getPublic<AnnouncementBar>("AnnouncementBars/current", SITE_TAGS.announcement);
}

/** Published questions in display order; rows without text are dropped so no empty accordion renders. */
export async function getPublishedFaqs(limit = 100): Promise<Faq[]> {
  const page = await getPublic<PagedList<Faq>>(`Faqs?page=1&pageSize=${limit}&onlyActives=true`, SITE_TAGS.faqs);
  return (page?.records ?? []).filter((f) => f.question?.trim() && f.answer?.trim());
}
