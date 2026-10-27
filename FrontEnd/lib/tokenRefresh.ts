import { serverApiBaseUrl } from "@lib/api";

export type RefreshResult =
  | { ok: true; accessToken: string; refreshToken: string | null }
  // "rejected": the API refused the token (expired, revoked) — the session is over.
  // "unavailable": the API could not be reached or answered oddly — keep the session and let the user retry.
  | { ok: false; reason: "rejected" | "unavailable" };

/**
 * The API rotates refresh tokens: using one revokes it. A dashboard that comes back after the access token
 * expired fires several requests at once, and each would refresh with the same token — the first wins, the
 * rest fail, and the user looks signed out. So calls for the same refresh token share one request, and a
 * success is remembered briefly for requests that arrive with the old cookie just after it.
 */
const GRACE_MS = 30_000;
const pending = new Map<string, Promise<RefreshResult>>();

async function callRefresh(accessToken: string | undefined, refreshToken: string): Promise<RefreshResult> {
  try {
    const response = await fetch(`${serverApiBaseUrl}/Identity/refresh-token`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ accessToken, refreshToken }),
      cache: "no-store",
    });
    if (response.status >= 500) return { ok: false, reason: "unavailable" };
    const data = await response.json().catch(() => null);
    if (!data) return { ok: false, reason: "unavailable" };
    if (!response.ok || !data.isSuccess || !data.data?.accessToken) return { ok: false, reason: "rejected" };
    return {
      ok: true,
      accessToken: data.data.accessToken as string,
      refreshToken: (data.data.refreshToken as string | undefined) ?? null,
    };
  } catch {
    return { ok: false, reason: "unavailable" };
  }
}

export function refreshTokens(accessToken: string | undefined, refreshToken: string): Promise<RefreshResult> {
  const existing = pending.get(refreshToken);
  if (existing) return existing;
  const job = callRefresh(accessToken, refreshToken).then((result) => {
    // Failures are forgotten at once so a retry asks the API again; successes stay for the grace window.
    if (result.ok) setTimeout(() => pending.delete(refreshToken), GRACE_MS);
    else pending.delete(refreshToken);
    return result;
  });
  pending.set(refreshToken, job);
  return job;
}
