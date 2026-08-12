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
        if (!refreshed) {
          deleteClientCookie(SESSION_FLAG_COOKIE);
          await fetch(`${browserAuthBaseUrl}/logout`, {
            method: "POST",
            credentials: "include",
          }).catch(() => undefined);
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

async function refreshAccessToken(): Promise<boolean> {
  try {
    const response = await fetch(`${browserAuthBaseUrl}/refresh`, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({}),
    });
    if (!response.ok) return false;
    const data = await response.json();
    return Boolean(data.isSuccess);
  } catch (err) {
    console.error("Refresh token error:", err);
    return false;
  }
}
