import { jwtDecode } from "jwt-decode";
import { revalidateTag } from "next/cache";
import { cookies } from "next/headers";
import { NextResponse } from "next/server";

import { ACCESS_COOKIE } from "@lib/auth-cookies";
import { SITE_TAG_LIST } from "@lib/siteTags";
import type { TokenPayload } from "@models/index";

export const dynamic = "force-dynamic";

const EDITOR_ROLES = new Set(["Director", "Staff", "Developer"]);

function isEditor(token: string | undefined) {
  if (!token) return false;
  try {
    const role = jwtDecode<TokenPayload>(token).role;
    return (Array.isArray(role) ? role : role ? [role] : []).some((r) => EDITOR_ROLES.has(r));
  } catch {
    return false;
  }
}

/**
 * Called by the panel after it saves the theme, the announcement bar or the FAQ, so the public site shows the
 * change on the next request instead of after the one-minute cache. It only refreshes public data, never
 * returns any; still, it is limited to signed-in staff and to the known site tags.
 */
export async function POST(req: Request) {
  const access = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!access) {
    return NextResponse.json({ isSuccess: false, error: "Unauthorized" }, { status: 401 });
  }
  if (!isEditor(access)) {
    return NextResponse.json({ isSuccess: false, error: "Forbidden" }, { status: 403 });
  }

  const body = (await req.json().catch(() => null)) as { tags?: unknown } | null;
  const tags = Array.isArray(body?.tags) ? body.tags.filter((t): t is string => typeof t === "string" && SITE_TAG_LIST.includes(t)) : [];
  for (const tag of tags) revalidateTag(tag, { expire: 0 });
  return NextResponse.json({ isSuccess: true, data: { revalidated: tags } });
}
