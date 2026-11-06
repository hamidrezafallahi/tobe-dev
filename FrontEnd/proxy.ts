import { jwtDecode } from "jwt-decode";
import { NextResponse, type NextRequest } from "next/server";

import {
  ACCESS_COOKIE,
  REFRESH_COOKIE,
  SESSION_FLAG_COOKIE,
  accessCookieOptions,
  refreshCookieOptions,
  sessionFlagCookieOptions,
} from "@lib/auth-cookies";
import { refreshTokens } from "@lib/tokenRefresh";

/** Renew a little before expiry, so a request that leaves now still reaches the API with a valid token. */
const EXPIRY_MARGIN_MS = 30_000;

const API_PREFIX = "/auth/bff/";
/** Hands the access token to SignalR; a reconnect after the token expired must get a renewed one. */
const WS_TOKEN_PATH = "/auth/ws-token";
/** Public class link: open to visitors without an account, who can enter as a guest. */
const JOIN_PREFIX = "/join/";
/** Pages of the signed-in panel; a guest account (public class link) has nothing there. */
const PANEL_PREFIXES = ["/dashboard", "/account"];

/** Optimistic check of the token's own expiry; the API still verifies the signature on every call. */
function isFresh(token: string | undefined) {
  if (!token) return false;
  try {
    const { exp } = jwtDecode<{ exp?: number }>(token);
    return typeof exp === "number" && exp * 1000 - EXPIRY_MARGIN_MS > Date.now();
  } catch {
    return false;
  }
}

function roleOf(token: string | undefined) {
  if (!token) return undefined;
  try {
    const { role } = jwtDecode<{ role?: string | string[] }>(token);
    return Array.isArray(role) ? role[0] : role;
  } catch {
    return undefined;
  }
}

/** A guest who wanders into the panel goes to the home page instead of a panel full of refusals. */
function guestOutOfPanel(request: NextRequest, accessToken: string | undefined) {
  const path = request.nextUrl.pathname;
  if (roleOf(accessToken) !== "Guest" || !PANEL_PREFIXES.some((p) => path === p || path.startsWith(`${p}/`))) return null;
  return NextResponse.redirect(new URL("/", request.url));
}

function clearSessionCookies(res: NextResponse) {
  res.cookies.set(ACCESS_COOKIE, "", { httpOnly: true, path: "/", maxAge: 0 });
  res.cookies.set(REFRESH_COOKIE, "", { httpOnly: true, path: "/", maxAge: 0 });
  res.cookies.set(SESSION_FLAG_COOKIE, "", { path: "/", maxAge: 0 });
  return res;
}

/** Sends a page request to the login page and brings the user back to it after signing in. */
function toLogin(request: NextRequest, expired: boolean) {
  const url = new URL("/login", request.url);
  url.searchParams.set("next", request.nextUrl.pathname + request.nextUrl.search);
  if (expired) url.searchParams.set("expired", "1");
  return clearSessionCookies(NextResponse.redirect(url));
}

/** Same answer the API gives for a rejected token, so the browser ends the session the same way. */
function sessionEnded() {
  return clearSessionCookies(
    NextResponse.json(
      { isSuccess: false, error: "Session expired" },
      { status: 401, headers: { "WWW-Authenticate": 'Bearer error="invalid_token"' } }
    )
  );
}

/**
 * Keeps the access/refresh token cycle in one place: a signed-in page or BFF call that arrives with an
 * expired (or missing) access token is refreshed here before it runs. A session that can no longer be
 * refreshed sends pages to the login page and BFF calls back with 401. If the API cannot be reached the
 * request goes through untouched, so the page can show its own retry instead of signing the user out.
 */
export async function proxy(request: NextRequest) {
  const isApi = request.nextUrl.pathname.startsWith(API_PREFIX) || request.nextUrl.pathname === WS_TOKEN_PATH;
  const isJoin = request.nextUrl.pathname.startsWith(JOIN_PREFIX);
  const accessToken = request.cookies.get(ACCESS_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_COOKIE)?.value;

  if (isFresh(accessToken)) return guestOutOfPanel(request, accessToken) ?? NextResponse.next();

  // Guests use the BFF for public data too; the API decides what they may see.
  // The join page asks a visitor without a session whether to sign in or enter as a guest.
  if (!refreshToken) return isApi || isJoin ? NextResponse.next() : toLogin(request, Boolean(accessToken));

  const refreshed = await refreshTokens(accessToken, refreshToken);
  if (!refreshed.ok) {
    if (refreshed.reason === "unavailable") return NextResponse.next();
    if (isJoin) return clearSessionCookies(NextResponse.next());
    return isApi ? sessionEnded() : toLogin(request, true);
  }
  const outOfPanel = guestOutOfPanel(request, refreshed.accessToken);
  if (outOfPanel) return outOfPanel;

  // The page or route handler serving this request reads the new tokens; the browser keeps them for the next ones.
  request.cookies.set(ACCESS_COOKIE, refreshed.accessToken);
  if (refreshed.refreshToken) request.cookies.set(REFRESH_COOKIE, refreshed.refreshToken);
  const res = NextResponse.next({ request: { headers: request.headers } });
  res.cookies.set(ACCESS_COOKIE, refreshed.accessToken, accessCookieOptions);
  if (refreshed.refreshToken) res.cookies.set(REFRESH_COOKIE, refreshed.refreshToken, refreshCookieOptions);
  res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);
  return res;
}

export const config = {
  matcher: ["/dashboard/:path*", "/account/:path*", "/classroom/:path*", "/join/:path*", "/auth/bff/:path*", "/auth/ws-token"],
};
