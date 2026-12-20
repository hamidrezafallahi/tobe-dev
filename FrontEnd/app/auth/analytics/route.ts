import { NextRequest, NextResponse } from "next/server";
import { serverApiBaseUrl, siteBaseUrl } from "@lib/api";

export async function POST(request: NextRequest) {
  if (process.env.PUBLIC_ANALYTICS_ENABLED !== "true") return new NextResponse(null, { status: 204 });
  const origin = request.headers.get("origin");
  if (origin && origin !== request.nextUrl.origin && origin !== new URL(siteBaseUrl).origin) return new NextResponse(null, { status: 403 });
  const text = await request.text();
  if (text.length > 1024) return new NextResponse(null, { status: 413 });
  let body: { pageKind?: unknown; event?: unknown };
  try { body = JSON.parse(text); } catch { return new NextResponse(null, { status: 400 }); }
  if (!body || typeof body.pageKind !== "string" || typeof body.event !== "string") return new NextResponse(null, { status: 400 });
  try {
    const response = await fetch(`${serverApiBaseUrl}/PublicAnalytics`, { method: "POST",
      headers: { "Content-Type": "application/json" }, body: JSON.stringify({ pageKind: body.pageKind, event: body.event }), signal: AbortSignal.timeout(5000) });
    return new NextResponse(null, { status: response.status });
  } catch { return new NextResponse(null, { status: 503 }); }
}
