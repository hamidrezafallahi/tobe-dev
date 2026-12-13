import { createHash, createHmac, timingSafeEqual } from "node:crypto";
import { cookies } from "next/headers";
import { ACCESS_COOKIE } from "@lib/auth-cookies";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

const fields = ["client_id", "redirect_uri", "response_type", "scope", "state",
  "code_challenge", "code_challenge_method", "resource", "response_mode"] as const;
const labels: Record<string, string> = {
  "user.profile.read": "مشاهده پروفایل / Read profile",
  "student.classes.read": "مشاهده کلاس‌های خود / Read own classes",
  "student.placement.read": "مشاهده تعیین سطح خود / Read own placement",
  "student.assignments.read": "مشاهده تکالیف خود / Read own assignments",
  "student.progress.read": "مشاهده پیشرفت خود / Read own progress",
  "student.invoices.read": "مشاهده صورتحساب‌های خود / Read own invoices",
  "student.notifications.read": "مشاهده اعلان‌های خود / Read own notifications",
  "teacher.classes.read": "مشاهده کلاس‌های تدریس / Read assigned classes",
  "teacher.attendance.read": "مشاهده حضور و غیاب کلاس‌های خود / Read assigned attendance",
  "teacher.assignments.read": "مشاهده تکالیف کلاس‌های خود / Read assigned assignments",
  "teacher.gradebook.read": "مشاهده کارنامه زبان‌آموزان کلاس‌های خود / Read assigned class gradebook",
};
const security = {
  "Cache-Control": "private, no-store",
  "Content-Security-Policy": "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'",
  "Referrer-Policy": "no-referrer",
  "X-Content-Type-Options": "nosniff",
  "X-Frame-Options": "DENY",
};
function escape(value: unknown): string {
  const chars: Record<string, string> = { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" };
  return String(value ?? "").replace(/[&<>"']/g, c => chars[c] ?? c);
}
function html(body: string, status = 200) {
  return new Response('<!doctype html><html lang="fa" dir="rtl"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>توبی — مجوز اتصال ایجنت</title><style>body{font:16px/1.8 system-ui,sans-serif;background:#f7f7f7;color:#222;margin:0}main{max-width:640px;margin:32px auto;padding:24px;background:white;border:1px solid #ddd;border-radius:12px}button,a{font:inherit}button{padding:10px 18px;margin:8px;cursor:pointer}code{overflow-wrap:anywhere;direction:ltr;unicode-bidi:isolate}li{margin:8px 0}</style><main><h1>مجوز اتصال ایجنت / Agent access</h1>'+body+'</main></html>',
    {status, headers: {...security, "Content-Type":"text/html; charset=utf-8"}});
}
function config() {
  try {
    const issuer = new URL(process.env.TOBE_MCP_OAUTH_ISSUER ?? "");
    const origin = new URL(process.env.TOBE_MCP_CONSENT_ORIGIN ?? "");
    const secret = process.env.TOBE_MCP_CONSENT_TICKET_SECRET ?? "";
    const bridge = process.env.TOBE_MCP_CONSENT_BRIDGE_SECRET ?? "";
    if (issuer.protocol !== "https:" || issuer.pathname !== "/api/mcp-identity/" ||
      issuer.username || issuer.password || issuer.search || issuer.hash ||
      origin.protocol !== "https:" || origin.pathname !== "/" || origin.username || origin.password || origin.search || origin.hash ||
      Buffer.byteLength(secret) < 32 || Buffer.byteLength(bridge) < 32 || secret === bridge) return null;
    return {issuer, origin, secret, bridge};
  } catch { return null; }
}
type Config = NonNullable<ReturnType<typeof config>>;
function requestFields(params: URLSearchParams, cfg: Config): string[] | null {
  if (fields.some(k => params.getAll(k).length !== 1)) return null;
  const values = fields.map(k => params.get(k)!);
  const [id, callback, response, scope, state, challenge, method, resource, mode] = values;
  if (!/^delegated-[a-z0-9][a-z0-9._-]{0,53}$/.test(id) || response !== "code" || mode !== "query" ||
    method !== "S256" || !/^[A-Za-z0-9_-]{43}$/.test(challenge) || state.length < 16 || state.length > 512 ||
    resource !== cfg.issuer.origin + "/mcp/user" || callback.length > 500) return null;
  const scopes = scope.split(" ");
  if (scopes.some(s => !Object.hasOwn(labels, s)) || new Set(scopes).size !== scopes.length) return null;
  try {
    const uri = new URL(callback);
    if (uri.protocol !== "https:" || uri.username || uri.password || uri.search || uri.hash || uri.href !== callback) return null;
  } catch { return null; }
  return values;
}
function ticket(cfg: Config, access: string, values: string[], expires: number) {
  return createHmac("sha256", cfg.secret).update(JSON.stringify([values, expires,
    createHash("sha256").update(access).digest("hex")])).digest("hex");
}
function hidden(name: string, value: string) { return '<input type="hidden" name="'+escape(name)+'" value="'+escape(value)+'">'; }
async function upstream(cfg: Config, access: string, path: string, body?: URLSearchParams) {
  return fetch(new URL(path, cfg.issuer), {
    method: body ? "POST" : "GET",
    headers: { Authorization: "Bearer " + access, "X-Tobe-Consent-Bridge": cfg.bridge,
      ...(body ? {"Content-Type":"application/x-www-form-urlencoded"} : {}) },
    body, cache: "no-store", redirect: "manual", signal: AbortSignal.timeout(10000),
  });
}

export async function GET(req: Request) {
  const cfg = config();
  if (!cfg) return html("این قابلیت هنوز فعال نیست. / Not enabled.", 404);
  const params = new URL(req.url).searchParams;
  const values = requestFields(params, cfg);
  if (!values && params.size === 0) return manageGrants(cfg);
  if (!values) return html("درخواست نامعتبر است. / Invalid request.", 400);
  const access = (await cookies()).get(ACCESS_COOKIE)?.value;
  const signIn = '<p>در تب جداگانه وارد حساب شوید و سپس همین صفحه را دوباره بارگذاری کنید.</p><a href="/login" target="_blank" rel="noopener noreferrer">ورود / Sign in</a>';
  if (!access) return html(signIn, 401);
  try {
    const res = await upstream(cfg, access, "consent-session");
    if (!res.ok) return html(signIn, 401);
    const session = await res.json() as {userId: number; primaryRole: string; scopes: string[]};
    if (!Number.isSafeInteger(session.userId) || !Array.isArray(session.scopes) ||
      values[3].split(" ").some(s => !session.scopes.includes(s))) return html("دسترسی درخواستی برای نقش فعلی مجاز نیست.", 403);
    const expires = Date.now() + 300000;
    return html("<p>حساب فعلی: <strong>"+escape(session.userId)+" — "+escape(session.primaryRole)+"</strong></p>"+
      "<p>درخواست دسترسی از کلاینت <code>"+escape(values[0])+"</code>:</p><ul>"+
      values[3].split(" ").map(s=>"<li>"+escape(labels[s])+"</li>").join("")+"</ul>"+
      "<p>مقصد بازگشت: <code>"+escape(values[1])+"</code></p><p>فقط دسترسی خواندن؛ هیچ تغییر اطلاعات، ثبت‌نام، نمره یا پرداختی انجام نمی‌شود. مجوز با خروج یا تغییر نشست از اعتبار می‌افتد. قابلیت‌های عملیاتی در این مرحله هنوز فعال نیستند.</p>"+
      '<form method="post" action="/auth/agent-consent">'+hidden("expires",String(expires))+hidden("ticket",ticket(cfg,access,values,expires))+
      fields.map((k,i)=>hidden(k,values[i])).join("")+
      '<button name="decision" value="approve">تأیید / Allow</button><button name="decision" value="deny">رد / Deny</button></form>');
  } catch { return html("سرویس مجوز در دسترس نیست.", 503); }
}
export async function POST(req: Request) {
  const cfg = config();
  if (!cfg) return html("Not enabled.", 404);
  if (req.headers.get("origin") !== cfg.origin.origin ||
    (req.headers.has("sec-fetch-site") && req.headers.get("sec-fetch-site") !== "same-origin") ||
    !req.headers.get("content-type")?.startsWith("application/x-www-form-urlencoded")) return html("Invalid origin.",403);
  const access = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!access) return html("Sign in again.",401);
  if (Number(req.headers.get("content-length") ?? 0) > 8192) return html("Request too large.",413);
  const raw = await req.text();
  if (Buffer.byteLength(raw)>8192) return html("Request too large.",413);
  const params = new URLSearchParams(raw);
  if ([...params.keys()].some(k=>params.getAll(k).length!==1)) return html("Invalid request.",400);
  if (params.get("action") === "revoke") return revokeGrant(cfg,access,params);
  const values = requestFields(params,cfg);
  const expires=Number(params.get("expires")), provided=params.get("ticket")??"", decision=params.get("decision")??"";
  if (!values || !["approve","deny"].includes(decision) || !Number.isSafeInteger(expires) ||
    expires<Date.now() || expires>Date.now()+300000 || !/^[a-f0-9]{64}$/.test(provided) ||
    !timingSafeEqual(Buffer.from(provided,"hex"),Buffer.from(ticket(cfg,access,values,expires),"hex"))) return html("Invalid consent session.",403);
  try {
    const form=new URLSearchParams(fields.map((k,i):[string,string]=>[k,values[i]]));
    form.set("decision",decision);
    // Forward only the already verified, cookie-bound consent ticket to the trusted issuer.
    form.set("consent_ticket",provided);
    form.set("consent_expires",String(expires));
    const res=await upstream(cfg,access,"authorize",form);
    const location=res.headers.get("location");
    if (![302,303].includes(res.status)||!location) return html("صدور مجوز تأیید نشد.",400);
    const target=new URL(location), registered=new URL(values[1]);
    if (target.origin!==registered.origin||target.pathname!==registered.pathname||target.username||target.password||target.hash||
      target.searchParams.getAll("state").length!==1||target.searchParams.get("state")!==values[4]||
      (target.searchParams.has("code")===target.searchParams.has("error"))||
      (decision==="deny"&&target.searchParams.has("code"))) return html("Invalid authorization response.",502);
    return new Response(null,{status:303,headers:{...security,Location:target.href}});
  } catch { return html("Authorization service unavailable.",503); }
}

function grantTicket(cfg: Config, access: string, id: string, expires: number) {
  return ticket(cfg, access, ["revoke-grant", id], expires);
}
const grantIdPattern = /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/i;
async function manageGrants(cfg: Config) {
  const access = (await cookies()).get(ACCESS_COOKIE)?.value;
  if (!access) return html('<p>ابتدا وارد حساب شوید.</p><a href="/login">ورود</a>',401);
  try {
    const res = await upstream(cfg,access,"consent-grants");
    if (!res.ok) return html("دریافت مجوزها ممکن نیست.",res.status === 401 ? 401 : 503);
    const data = await res.json() as {grants: {id:string;clientId:string;scopes:string[]}[];truncated:boolean};
    if (!Array.isArray(data.grants)) return html("Invalid grant response.",502);
    const expires = Date.now()+300000;
    const entries = data.grants.map(g => {
      if (!grantIdPattern.test(g.id) || !Array.isArray(g.scopes)) return "";
      return '<li><code>'+escape(g.clientId)+'</code><ul>'+g.scopes.map(s=>'<li>'+escape(labels[s]??s)+'</li>').join("")+'</ul>'+
        '<form method="post" action="/auth/agent-consent">'+hidden("action","revoke")+hidden("grant_id",g.id)+
        hidden("expires",String(expires))+hidden("ticket",grantTicket(cfg,access,g.id,expires))+
        '<button type="submit">لغو این مجوز / Revoke</button></form></li>';
    });
    return html("<p>مجوزهای ثبت‌شده حساب شما؛ ممکن است برخی با تغییر نشست دیگر قابل استفاده نباشند.</p>"+
      (entries.length ? "<ul>"+entries.join("")+"</ul>" : "<p>مجوزی یافت نشد.</p>")+
      (data.truncated ? "<p>فهرست محدود است؛ برای مجوزهای دیگر با پشتیبانی تماس بگیرید.</p>" : ""));
  } catch { return html("سرویس مجوز در دسترس نیست.",503); }
}
async function revokeGrant(cfg: Config, access: string, params: URLSearchParams) {
  const id=params.get("grant_id")??"", provided=params.get("ticket")??"", expires=Number(params.get("expires"));
  if ([...params.keys()].some(k=>!["action","grant_id","ticket","expires"].includes(k)) ||
    !grantIdPattern.test(id) || !Number.isSafeInteger(expires) || expires<Date.now() || expires>Date.now()+300000 ||
    !/^[a-f0-9]{64}$/.test(provided) ||
    !timingSafeEqual(Buffer.from(provided,"hex"),Buffer.from(grantTicket(cfg,access,id,expires),"hex"))) return html("Invalid revocation session.",403);
  try {
    const res=await upstream(cfg,access,"consent-grants",new URLSearchParams({grant_id:id}));
    if (res.status!==204) return html("لغو مجوز تأیید نشد.",res.status===404?404:409);
    return new Response(null,{status:303,headers:{...security,Location:"/auth/agent-consent"}});
  } catch { return html("سرویس مجوز در دسترس نیست.",503); }
}
