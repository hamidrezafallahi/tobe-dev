import { serverApiBaseUrl } from "@lib/api";
import { revalidateTag } from "next/cache";
import { cookies } from "next/headers";
import { NextResponse } from "next/server";

import { ACCESS_COOKIE } from "@lib/auth-cookies";
import { SITE_TAG_LIST } from "@lib/siteTags";

export const dynamic = "force-dynamic";

const EDITOR_ROLES = new Set(["Director", "Staff", "Developer"]);

async function editorStatus(token: string): Promise<number> {
  try {
    const res=await fetch(`${serverApiBaseUrl}/Identity/me`,{headers:{Authorization:`Bearer ${token}`},cache:"no-store",signal:AbortSignal.timeout(10000)});
    if(!res.ok) return res.status===401?401:res.status===403?403:503;
    const result=await res.json();
    return result?.isSuccess && EDITOR_ROLES.has(result.data?.role)?200:403;
  } catch {return 503;}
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
  const status=await editorStatus(access);
  if(status!==200) return NextResponse.json({isSuccess:false},{status});

  const body = (await req.json().catch(() => null)) as { tags?: unknown } | null;
  const tags = Array.isArray(body?.tags) ? body.tags.filter((t): t is string => typeof t === "string" && SITE_TAG_LIST.includes(t)) : [];
  for (const tag of tags) revalidateTag(tag, { expire: 0 });
  return NextResponse.json({ isSuccess: true, data: { revalidated: tags } });
}
