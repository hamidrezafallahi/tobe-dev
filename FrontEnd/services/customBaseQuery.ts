import { Mutex } from "async-mutex";
import {
  BaseQueryApi,
  FetchArgs,
  fetchBaseQuery,
} from "@reduxjs/toolkit/query";

import { browserApiBaseUrl } from "@lib/api";
import { endSession, hasSessionFlag, isTokenRejected, refreshSession } from "@lib/session";

const mutex = new Mutex();

type QueryResult = Awaited<ReturnType<typeof baseQueryWithAuth>>;

function tokenRejected(result: QueryResult) {
  return isTokenRejected(result?.error?.status, result?.meta?.response?.headers);
}

function wasSignedIn(api: BaseQueryApi) {
  return Boolean((api.getState() as { auth?: { isAuthenticated?: boolean } }).auth?.isAuthenticated) || hasSessionFlag();
}

const sessionEnded = {
  error: {
    status: 401,
    data: { isSuccess: false, code: "invalid_refresh_token" },
  },
} as const;

/**
 * The proxy renews an expired access token before the call reaches the API, so a token rejection here means
 * that renewal was not enough. Refresh once more and retry; if the API still refuses, the session is over and
 * the user goes to the login page from wherever they are.
 */
export async function customBaseQuery(
  args: string | FetchArgs,
  api: BaseQueryApi,
  extraOptions: object
) {
  await mutex.waitForUnlock();

  let result = await baseQueryWithAuth(args, api, extraOptions);
  if (!tokenRejected(result)) return result;

  // Read before refreshing: a refused refresh clears the session flag cookie.
  const signedIn = wasSignedIn(api);

  if (!mutex.isLocked()) {
    const release = await mutex.acquire();
    try {
      const refreshed = await refreshSession();
      // The API could not be reached: keep the session, the page offers a retry.
      if (refreshed === "unavailable") return result;
      if (refreshed === "ended") {
        await endSession(signedIn);
        return sessionEnded;
      }
    } finally {
      release();
    }
  } else {
    await mutex.waitForUnlock();
  }

  result = await baseQueryWithAuth(args, api, extraOptions);
  if (tokenRejected(result)) {
    await endSession(signedIn);
    return sessionEnded;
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
