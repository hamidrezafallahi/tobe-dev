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
import type { TokenPayload, UserRole } from "@models/index";

function resolveRole(accessToken: string): UserRole {
  try {
    const decoded = jwtDecode<TokenPayload>(accessToken);
    const role = decoded?.role;
    if (Array.isArray(role)) return (role[0] as UserRole) || "Student";
    if (role) return role as UserRole;
  } catch {
    // keep default
  }
  return "Student";
}

export async function POST(req: Request) {
  try {
    const body = await req.json();

    const response = await fetch(`${serverApiBaseUrl}/Identity/login`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
      cache: "no-store",
    });

    const raw = await response.text();
    let data: {
      isSuccess?: boolean;
      error?: string;
      data?: {
        accessToken?: string;
        refreshToken?: string;
        mustChangePassword?: boolean;
      };
    };

    try {
      data = JSON.parse(raw) as typeof data;
    } catch {
      return NextResponse.json(
        {
          isSuccess: false,
          error:
            response.status >= 500
              ? "Backend login failed"
              : "Invalid login response",
        },
        { status: 502 }
      );
    }

    if (!response.ok || !data?.isSuccess || !data.data?.accessToken) {
      return NextResponse.json(
        data?.isSuccess === false
          ? data
          : { isSuccess: false, error: data?.error ?? "Login failed" },
        { status: response.ok ? 400 : response.status }
      );
    }

    const { accessToken, refreshToken } = data.data;
    const role = resolveRole(accessToken);
    let userId = "";
    let fullName = "";
    let email = "";
    try {
      const decoded = jwtDecode<TokenPayload>(accessToken);
      userId = decoded.sub || "";
      fullName = decoded.name || decoded.unique_name || "";
      email =
        (Array.isArray(decoded.email) ? decoded.email[0] : decoded.email) ||
        "";
    } catch {
      // ignore
    }

    const res = NextResponse.json({
      isSuccess: true,
      data: {
        role,
        userId,
        fullName,
        email,
        mustChangePassword: Boolean(data.data.mustChangePassword),
      },
    });

    res.cookies.set(ACCESS_COOKIE, accessToken, accessCookieOptions);
    if (refreshToken) {
      res.cookies.set(REFRESH_COOKIE, refreshToken, refreshCookieOptions);
    }
    res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);

    return res;
  } catch {
    return NextResponse.json(
      { isSuccess: false, error: "Login proxy failed" },
      { status: 500 }
    );
  }
}
