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

export async function passwordAuth(req: Request, endpoint: "login" | "register") {
  try {
    if (endpoint === "register" && req.headers.get("content-type")?.split(";")[0].trim().toLowerCase() !== "application/json")
      return NextResponse.json({ isSuccess: false }, { status: 415 });
    const body = await req.json();

    const response = await fetch(`${serverApiBaseUrl}/Identity/${endpoint}`, {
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
      return routeFailure(endpoint === "login" ? "Login" : "Register", 502, "service_unavailable", `API answered ${response.status} without JSON`);
    }

    if (!response.ok || !data?.isSuccess || !data.data?.accessToken) {
      return NextResponse.json(
        endpoint === "register" ? { isSuccess: false, error: "Registration could not be completed." } :
        data?.isSuccess === false
          ? data
          : { isSuccess: false, error: data?.error ?? "Login failed" },
        { status: response.ok ? 400 : response.status }
      );
    }

    const { accessToken, refreshToken } = data.data;
    const role = resolveRole(accessToken);
    if (endpoint === "register" && (role !== "Student" || !refreshToken))
      return routeFailure("Register", 502, "service_unavailable", "Unexpected registration session");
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

    res.headers.set("Cache-Control", "no-store");
    res.cookies.set(ACCESS_COOKIE, accessToken, accessCookieOptions);
    if (refreshToken) {
      res.cookies.set(REFRESH_COOKIE, refreshToken, refreshCookieOptions);
    }
    res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);

    return res;
  } catch (cause) {
    // Never log arbitrary parser/upstream exception content from credential requests.
    return routeFailure(endpoint === "login" ? "Login" : "Register", 502, "service_unavailable",
      cause instanceof Error ? cause.name : "Request failed");
  }
}
