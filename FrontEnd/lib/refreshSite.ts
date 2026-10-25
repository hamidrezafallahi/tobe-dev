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
 * Full page load after the live theme changed. router.refresh() is not enough on panel pages: their first render
 * falls back to the client (the session only exists there), and React then keeps the server-rendered
 * <style id="site-theme"> next to its own copy without ever updating it, so the old colours would linger.
 */
export function reloadWithTheme(href?: string) {
  if (href) window.location.assign(href);
  else window.location.reload();
}
