import { jwtDecode } from "jwt-decode";
import { NextResponse } from "next/server";

import { serverApiBaseUrl } from "@lib/api";
import {
  ACCESS_COOKIE,
  REFRESH_COOKIE,
  SESSION_FLAG_COOKIE,
  accessCookieOptions,
  refreshCookieOptions,
  sessionFlagCookieOptions,
} from "@lib/auth-cookies";
import { routeFailure } from "@lib/routeFailure";
import type { TokenPayload } from "@models/index";

/**
 * Public class link without an account: the API makes a guest account that can reach only the
 * classroom; its tokens become the usual session cookies so the room works exactly as for a member.
 */
export async function POST(req: Request) {
  try {
    const body = (await req.json()) as { token?: string; firstName?: string; lastName?: string; phone?: string; isForeignNational?: boolean; phoneCountryCode?: string };
    const token = String(body.token ?? "").trim();
    if (!token) return routeFailure("Guest join", 400, "this_class_link_is_not_valid");

    const headers: Record<string, string> = { "Content-Type": "application/json" };
    // The API limits guest sign-ups per visitor; without this every guest would share the web server's address.
    const forwarded = req.headers.get("x-forwarded-for");
    if (forwarded) headers["X-Forwarded-For"] = forwarded;

    const response = await fetch(`${serverApiBaseUrl}/LiveSessions/public/${encodeURIComponent(token)}/guest`, {
      method: "POST",
      headers,
      body: JSON.stringify({ firstName: body.firstName, lastName: body.lastName, phone: body.phone,
        isForeignNational: body.isForeignNational, phoneCountryCode: body.phoneCountryCode }),
      cache: "no-store",
    });

    let data: {
      isSuccess?: boolean;
      error?: string;
      code?: string;
      args?: Record<string, string | number>;
      traceId?: string;
      data?: { sessionId?: number; accessToken?: string; refreshToken?: string };
    } = {};
    try {
      data = (await response.json()) as typeof data;
    } catch {
      // keep the empty payload; the status below still tells the page what happened
    }

    if (!response.ok || !data.isSuccess || !data.data?.accessToken || !data.data.sessionId) {
      return NextResponse.json(
        { isSuccess: false, error: data.error, code: data.code, args: data.args, traceId: data.traceId },
        { status: response.ok ? 400 : response.status }
      );
    }

    const { accessToken, refreshToken, sessionId } = data.data;
    let userId = "";
    let fullName = "";
    try {
      const decoded = jwtDecode<TokenPayload>(accessToken);
      userId = decoded.sub || "";
      fullName = decoded.name || decoded.unique_name || "";
    } catch {
      // ignore
    }

    const res = NextResponse.json({ isSuccess: true, data: { sessionId, userId, fullName, role: "Guest" } });
    res.cookies.set(ACCESS_COOKIE, accessToken, accessCookieOptions);
    if (refreshToken) res.cookies.set(REFRESH_COOKIE, refreshToken, refreshCookieOptions);
    res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);
    return res;
  } catch (cause) {
    return routeFailure("Guest join", 502, "service_unavailable", cause);
  }
}
