import { NextResponse } from "next/server";

/**
 * A failed answer from the app's own /auth routes, in the API's envelope. The cause goes to the server log with the
 * same reference the visitor sees; the message is for developers and never shown.
 */
export function routeFailure(where: string, status: number, code: string, cause?: unknown) {
  const traceId = crypto.randomUUID().replaceAll("-", "").slice(0, 12);
  if (cause !== undefined) console.error(`[${where}] failed TraceId=${traceId}`, cause);
  return NextResponse.json(
    { isSuccess: false, error: `${where} failed`, statusCode: status, code, traceId },
    { status }
  );
}
