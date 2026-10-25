import { cookies } from "next/headers";
import { NextRequest, NextResponse } from "next/server";

import { serverApiBaseUrl } from "@lib/api";
import {
  ACCESS_COOKIE,
  REFRESH_COOKIE,
  SESSION_FLAG_COOKIE,
  accessCookieOptions,
  refreshCookieOptions,
  sessionFlagCookieOptions,
} from "@lib/auth-cookies";

export const dynamic = "force-dynamic";
export const maxDuration = 120;

/**
 * Bodies above this size (backup restore zips) are streamed to the API instead of being held in memory.
 * A streamed body cannot be replayed, so it skips the refresh-and-retry on 401; the panel refreshes the
 * session with a small request right before it sends one.
 */
const STREAM_BODY_BYTES = 8 * 1024 * 1024;

const REQUEST_HEADERS = [
  "content-type",
  "accept",
  "range",
  "if-range",
] as const;

const RESPONSE_HEADERS = [
  "content-type",
  "content-disposition",
  "content-length",
  "content-range",
  "accept-ranges",
  "etag",
  "last-modified",
  "cache-control",
] as const;

function copyHeaders(source: Headers, names: readonly string[]) {
  const headers = new Headers();
  for (const name of names) {
    const value = source.get(name);
    if (value) headers.set(name, value);
  }
  return headers;
}

type RouteContext = {
  params: Promise<{ path: string[] }>;
};

async function refreshTokens(
  accessToken: string | undefined,
  refreshToken: string
) {
  try {
    const response = await fetch(`${serverApiBaseUrl}/Identity/refresh-token`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ accessToken, refreshToken }),
      cache: "no-store",
    });
    const data = await response.json();
    if (!response.ok || !data?.isSuccess || !data.data?.accessToken) {
      return { ok: false as const };
    }
    return {
      ok: true as const,
      accessToken: data.data.accessToken as string,
      refreshToken: (data.data.refreshToken as string | undefined) ?? null,
    };
  } catch {
    return { ok: false as const };
  }
}

async function proxyToBackend(req: NextRequest, pathParts: string[]) {
  const path = pathParts.map(encodeURIComponent).join("/");
  const incomingUrl = new URL(req.url);
  const targetUrl = `${serverApiBaseUrl}/${path}${incomingUrl.search}`;

  const cookieStore = await cookies();
  let accessToken = cookieStore.get(ACCESS_COOKIE)?.value;
  const refreshToken = cookieStore.get(REFRESH_COOKIE)?.value;

  const headers = copyHeaders(req.headers, REQUEST_HEADERS);
  if (accessToken) headers.set("Authorization", `Bearer ${accessToken}`);

  const method = req.method.toUpperCase();
  const hasBody = method !== "GET" && method !== "HEAD";
  const stream = hasBody && Number(req.headers.get("content-length") ?? 0) > STREAM_BODY_BYTES;
  const body = !hasBody ? undefined : stream ? req.body : await req.arrayBuffer();

  let upstream = await fetch(targetUrl, {
    method,
    headers,
    body,
    cache: "no-store",
    // Node's fetch needs half-duplex to send a ReadableStream body.
    ...(stream ? { duplex: "half" } : {}),
  } as RequestInit);

  if (upstream.status === 401 && refreshToken && !stream) {
    const refreshed = await refreshTokens(accessToken, refreshToken);
    if (refreshed.ok) {
      accessToken = refreshed.accessToken;
      headers.set("Authorization", `Bearer ${accessToken}`);
      upstream = await fetch(targetUrl, {
        method,
        headers,
        body,
        cache: "no-store",
      });

      const res = new NextResponse(upstream.body, {
        status: upstream.status,
        headers: copyHeaders(upstream.headers, RESPONSE_HEADERS),
      });
      res.cookies.set(ACCESS_COOKIE, refreshed.accessToken, accessCookieOptions);
      if (refreshed.refreshToken) {
        res.cookies.set(
          REFRESH_COOKIE,
          refreshed.refreshToken,
          refreshCookieOptions
        );
      }
      res.cookies.set(SESSION_FLAG_COOKIE, "1", sessionFlagCookieOptions);
      return res;
    }
  }

  return new NextResponse(upstream.body, {
    status: upstream.status,
    headers: copyHeaders(upstream.headers, RESPONSE_HEADERS),
  });
}

async function handle(req: NextRequest, context: RouteContext) {
  const { path } = await context.params;
  if (!path?.length) {
    return NextResponse.json(
      { isSuccess: false, error: "Missing path" },
      { status: 400 }
    );
  }
  try {
    return await proxyToBackend(req, path);
  } catch {
    return NextResponse.json(
      { isSuccess: false, error: "BFF proxy failed" },
      { status: 502 }
    );
  }
}

export const GET = handle;
export const HEAD = handle;
export const POST = handle;
export const PUT = handle;
export const PATCH = handle;
export const DELETE = handle;
