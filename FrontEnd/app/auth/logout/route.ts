import { cookies } from "next/headers";
import { NextResponse } from "next/server";
import { serverApiBaseUrl } from "@lib/api";
import { ACCESS_COOKIE, REFRESH_COOKIE, SESSION_FLAG_COOKIE, accessCookieOptions, refreshCookieOptions, sessionFlagCookieOptions } from "@lib/auth-cookies";

export async function POST() {
  const jar=await cookies();
  const refresh=jar.get(REFRESH_COOKIE)?.value;
  const access=jar.get(ACCESS_COOKIE)?.value;
  let revoked=!refresh&&!access;
  try {
    if(refresh||access) {
      const response=await fetch(`${serverApiBaseUrl}/Identity/${refresh?"logout-refresh":"logout"}`,{
        method:"POST",cache:"no-store",signal:AbortSignal.timeout(10000),
        headers:refresh?{"Content-Type":"application/json"}:{Authorization:`Bearer ${access}`},
        ...(refresh?{body:JSON.stringify({refreshToken:refresh})}:{})
      });
      revoked=response.ok && (await response.json().catch(()=>null))?.isSuccess===true;
    }
  } catch { /* Local logout must still clear all cookies; do not claim remote revocation. */ }
  const res=NextResponse.json({isSuccess:revoked,localSignedOut:true},{status:revoked?200:503,headers:{"Cache-Control":"no-store"}});
  res.cookies.set(ACCESS_COOKIE,"",{...accessCookieOptions,maxAge:0});
  res.cookies.set(REFRESH_COOKIE,"",{...refreshCookieOptions,maxAge:0});
  res.cookies.set(SESSION_FLAG_COOKIE,"",{...sessionFlagCookieOptions,maxAge:0});
  return res;
}
