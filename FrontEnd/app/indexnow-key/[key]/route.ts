import { NextResponse } from "next/server";

export const dynamic = "force-dynamic";

const KEY_PATTERN = /^[A-Za-z0-9-]{8,128}$/;

function configuredKey(): string {
  return process.env.INDEXNOW_KEY?.trim() || process.env.IndexNow__Key?.trim() || "";
}

export async function GET(_request: Request, context: { params: Promise<{ key: string }> }) {
  const { key } = await context.params;
  const expected = configuredKey();

  if (!KEY_PATTERN.test(expected) || key !== expected) {
    return new NextResponse("Not found", {
      status: 404,
      headers: { "Cache-Control": "no-store" },
    });
  }

  return new NextResponse(expected, {
    status: 200,
    headers: {
      "Content-Type": "text/plain; charset=utf-8",
      "Cache-Control": "public, max-age=300",
    },
  });
}
