import { cookies } from "next/headers";
import { NextResponse } from "next/server";

import { ACCESS_COOKIE } from "@lib/auth-cookies";

/**
 * Returns the access token from httpOnly cookie for SignalR negotiate only.
 * Do not use this for general client API calls — prefer /auth/bff.
 */
export async function GET() {
  const cookieStore = await cookies();
  const token = cookieStore.get(ACCESS_COOKIE)?.value;

  if (!token) {
    return NextResponse.json(
      { isSuccess: false, error: "Unauthorized" },
      { status: 401 }
    );
  }

  return NextResponse.json({ isSuccess: true, token });
}
