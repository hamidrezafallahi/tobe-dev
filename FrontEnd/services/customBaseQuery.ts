import { Mutex } from "async-mutex";
import {
  BaseQueryApi,
  FetchArgs,
  fetchBaseQuery,
} from "@reduxjs/toolkit/query";

import { browserApiBaseUrl, browserAuthBaseUrl } from "@lib/api";
import { SESSION_FLAG_COOKIE } from "@lib/auth-cookies";

const mutex = new Mutex();

function deleteClientCookie(name: string) {
  if (typeof document === "undefined") return;
  document.cookie = `${name}=; path=/; max-age=0`;
}

export async function customBaseQuery(
  args: string | FetchArgs,
  api: BaseQueryApi,
  extraOptions: object
) {
  await mutex.waitForUnlock();

  let result = await baseQueryWithAuth(args, api, extraOptions);

  if (result?.error?.status === 401) {
    if (!mutex.isLocked()) {
      const release = await mutex.acquire();
      try {
        const refreshed = await refreshAccessToken();
        // The API could not be reached: keep the session, the page offers a retry.
        if (refreshed === "unavailable") return result;
        if (refreshed === "ended") {
          await endSession(api);
          return {
            error: {
              status: 401,
              data: "Unable to refresh token",
            },
          };
        }
      } finally {
        release();
      }
    } else {
      await mutex.waitForUnlock();
    }

    result = await baseQueryWithAuth(args, api, extraOptions);
  }

  return result;
}

async function baseQueryWithAuth(
  args: string | FetchArgs,
  api: BaseQueryApi,
  extraOptions: object
) {
  const rawBaseQuery = fetchBaseQuery({
    baseUrl: browserApiBaseUrl,
    credentials: "include",
  });

  return rawBaseQuery(args, api, extraOptions);
}

/** "ended" only when the server refused the refresh (401); anything else is a temporary failure. */
async function refreshAccessToken(): Promise<"ok" | "ended" | "unavailable"> {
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

/**
 * The refresh token is gone or expired. Someone who was signed in is sent to the login page (and back here
 * afterwards) instead of being left on "couldn't load, try again".
 */
async function endSession(api: BaseQueryApi) {
  deleteClientCookie(SESSION_FLAG_COOKIE);
  await fetch(`${browserAuthBaseUrl}/logout`, {
    method: "POST",
    credentials: "include",
  }).catch(() => undefined);
  if (typeof window === "undefined") return;
  const wasSignedIn = (api.getState() as { auth?: { isAuthenticated?: boolean } }).auth?.isAuthenticated;
  if (!wasSignedIn || window.location.pathname === "/login") return;
  // Wipe the saved session, then do a full navigation: the page reloads signed out, with no stale cache.
  const { persistor } = await import("@store/index");
  await persistor?.purge();
  const here = window.location.pathname + window.location.search;
  window.location.replace(`/login?next=${encodeURIComponent(here)}&expired=1`);
}
