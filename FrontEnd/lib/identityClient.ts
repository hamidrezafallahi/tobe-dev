import { errorText, failureOf } from "@lib/errors";
import type { Locale } from "@lib/i18n/locale";
import { endSession, hasSessionFlag, isTokenRejected } from "@lib/session";

export type IdentityTicket = { requestId: string; expiresAt: string; kind: "email" | "phone" };
export type IdentityResult<T> = { ok: true; data?: T } | { ok: false; status?: number; error: string };

export async function identityRequest<T>(path: string,locale: Locale,body?: object,method?: "POST" | "PUT"): Promise<IdentityResult<T>> {
  try {
    const res=await fetch("/auth/bff/"+path,{
      method:method??(body?"POST":"GET"),credentials:"include",cache:"no-store",
      ...(body?{headers:{"Content-Type":"application/json"},body:JSON.stringify(body)}:{})
    });
    const data=await res.json().catch(()=>null);
    if(isTokenRejected(res.status,res.headers)) await endSession(hasSessionFlag());
    if(!res.ok || !data?.isSuccess) return {ok:false,status:res.status,error:errorText(failureOf(res.status,data),locale)};
    return {ok:true,data:data.data as T};
  } catch {
    return {ok:false,error:errorText({kind:"network"},locale)};
  }
}

/** All sessions were revoked by a successful password/identity change. Clear local state as well. */
export async function leaveChangedSession() {
  await fetch("/auth/logout",{method:"POST",credentials:"include"}).catch(()=>undefined);
  try {
    const { persistor }=await import("@store/index");
    await persistor?.purge();
  } finally { window.location.replace("/login?expired=1"); }
}
