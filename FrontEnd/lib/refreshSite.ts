import type { SiteTag } from "@lib/siteTags";

/**
 * Asks the Next server to drop its cached copy of public site data after a panel save. Best effort: when it
 * fails the site still picks the change up within a minute, and the save itself already succeeded.
 */
export async function refreshSite(...tags: SiteTag[]) {
  try {
    await fetch("/auth/revalidate", {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ tags }),
    });
  } catch {
    /* the site refreshes on its own within a minute */
  }
}

/**
 * Repaints the open page with the live theme after it changed, without a reload: loads /theme.css again next to
 * the layout's copy (#site-theme) and, once it has loaded, turns the older copies off. The layout's element is
 * only disabled, never moved or removed, since React owns it. Call it after refreshSite(SITE_TAGS.theme).
 */
export function reloadThemeStylesheet(): Promise<void> {
  const layoutCopy = document.getElementById("site-theme") as HTMLLinkElement | null;
  const fresh = document.createElement("link");
  fresh.rel = "stylesheet";
  fresh.href = `/theme.css?v=${Date.now()}`;
  fresh.dataset.siteTheme = "live";
  return new Promise((resolve) => {
    fresh.onload = () => {
      document.querySelectorAll('link[data-site-theme="live"]').forEach((l) => {
        if (l !== fresh) l.remove();
      });
      if (layoutCopy) layoutCopy.disabled = true;
      resolve();
    };
    // A failed load keeps the colours already on the page; the next page load reads the stylesheet again.
    fresh.onerror = () => {
      fresh.remove();
      resolve();
    };
    document.head.appendChild(fresh);
  });
}
