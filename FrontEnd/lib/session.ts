import { browserAuthBaseUrl } from "@lib/api";
import { SESSION_FLAG_COOKIE } from "@lib/auth-cookies";

/**
 * A 401 from the API's token check, which always sends WWW-Authenticate. A 401 an endpoint returns itself
 * (a wrong current password, say) has no such header and must not end the session.
 */
export function isTokenRejected(status: number | string | undefined, headers: Headers | null | undefined) {
  return status === 401 && Boolean(headers?.has("www-authenticate"));
}

/** Whether this browser holds a session (the non-httpOnly flag the auth routes set next to the tokens). */
export function hasSessionFlag() {
  if (typeof document === "undefined") return false;
  return document.cookie.split("; ").some((c) => c.startsWith(`${SESSION_FLAG_COOKIE}=`) && c.length > SESSION_FLAG_COOKIE.length + 1);
}

/** "ended" only when the server refused the refresh (401); anything else is a temporary failure. */
export async function refreshSession(): Promise<"ok" | "ended" | "unavailable"> {
  try {
    const response = await fetch(`${browserAuthBaseUrl}/refresh`, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({}),
    });
    if (response.status === 401) return "ended";
    if (!response.ok) return "unavailable";
    const data = await response.json();
    return data.isSuccess ? "ok" : "unavailable";
  } catch (err) {
    console.error("Refresh token error:", err);
    return "unavailable";
  }
}

let ending = false;

/**
 * The session cannot be renewed. Someone who was signed in is sent to the login page (and back to where they
 * were afterwards), from wherever on the site they are, instead of being left on "couldn't load, try again".
 */
export async function endSession(wasSignedIn: boolean) {
  if (typeof window === "undefined" || ending) return;
  document.cookie = `${SESSION_FLAG_COOKIE}=; path=/; max-age=0`;
  await fetch(`${browserAuthBaseUrl}/logout`, { method: "POST", credentials: "include" }).catch(() => undefined);
  if (!wasSignedIn || window.location.pathname === "/login") return;
  ending = true;
  // Wipe the saved session, then do a full navigation: the page reloads signed out, with no stale cache.
  const { persistor } = await import("@store/index");
  await persistor?.purge();
  const here = window.location.pathname + window.location.search;
  window.location.replace(`/login?next=${encodeURIComponent(here)}&expired=1`);
}
