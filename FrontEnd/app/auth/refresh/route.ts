import { cookies } from "next/headers";
import { NextResponse } from "next/server";

import {
  ACCESS_COOKIE,
  REFRESH_COOKIE,
  SESSION_FLAG_COOKIE,
  accessCookieOptions,
  refreshCookieOptions,
  sessionFlagCookieOptions,
} from "@lib/auth-cookies";
import { refreshTokens } from "@lib/tokenRefresh";

export async function POST() {
  try {
    const cookieStore = await cookies();
    const refreshToken = cookieStore.get(REFRESH_COOKIE)?.value;
    const accessToken = cookieStore.get(ACCESS_COOKIE)?.value;

    if (!refreshToken) {
      return NextResponse.json(
        { isSuccess: false, message: "Refresh token not found" },
        { status: 401 }
      );
    }

    const refreshed = await refreshTokens(accessToken, refreshToken);

    if (!refreshed.ok && refreshed.reason === "unavailable") {
      return NextResponse.json(
        { isSuccess: false, message: "Refresh unavailable" },
        { status: 503 }
      );
    }

    if (!refreshed.ok) {
      const res = NextResponse.json(
        { isSuccess: false, message: "Refresh failed" },
        { status: 401 }
      );
      res.cookies.set(ACCESS_COOKIE, "", { httpOnly: true, path: "/", maxAge: 0 });
      res.cookies.set(REFRESH_COOKIE, "", { httpOnly: true, path: "/", maxAge: 0 });
      res.cookies.set(SESSION_FLAG_COOKIE, "", { path: "/", maxAge: 0 });
      return res;
    }

    const res = NextResponse.json({
      isSuccess: true,
      data: { refreshed: true },
    });

    res.cookies.set(
      ACCESS_COOKIE,
      refreshed.accessToken,
      accessCookieOptions
    );
    if (refreshed.refreshToken) {
      res.cookies.set(
        REFRESH_COOKIE,
        refreshed.refreshToken,
        refreshCookieOptions
      );
    }
    res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);

    return res;
  } catch (error) {
    console.error("REFRESH ERROR:", error);
    return NextResponse.json(
      { isSuccess: false, message: "Internal server error" },
      { status: 500 }
    );
  }
}
