import PublicShell from "@components/shell/PublicShell";
import { getI18n } from "@lib/i18n/server";
import Copy from "./Copy";

export const metadata = { title: "TOBE MCP", alternates: { canonical: "/developers/mcp" } };

export default async function Page() {
  const { locale } = await getI18n();
  const fa = locale === "fa";
  return <PublicShell><article className="mx-auto max-w-4xl px-4 py-10 space-y-6">
    <h1 className="h1">{fa ? "اتصال ایجنت‌ها به MCP توبی" : "Connect agents to TOBE MCP"}</h1>
    <p>{fa ? "دسترسی استاندارد به محتوای آموزش زبان، دوره‌ها و خدمات مجاز دانشجو و مدرس؛ بدون نیاز به افزونه اختصاصی." : "Standard access to language learning content, courses and authorized student and teacher services. No proprietary plugin required."}</p>
    <p>{fa ? "این آدرس‌ها قرارداد اتصال هستند؛ فعال‌سازی مسیرهای محافظت‌شده و پذیرش Production هنوز تکمیل و تأیید نشده است." : "These URLs define the connection contract. Protected endpoint activation and production acceptance are still pending."}</p>
    {([ ["", "عمومی؛ بدون ورود", "Public; anonymous published content"], ["/user", "کاربر؛ OAuth و رضایت کاربر", "Delegated; OAuth and user consent"], ["/service", "سرویس؛ کلاینت تأییدشده", "Workload; approved client"] ] as const).map(([suffix, persian, english]) => <section key={suffix}><h2 className="h3">{fa ? persian : english}</h2><Copy value={`https://2blanguage.com/mcp${suffix}`} /></section>)}
    <p>{fa ? "در کلاینت سازگار، Remote MCP با انتقال Streamable HTTP اضافه کنید. چرخه اتصال نسخه پشتیبانی‌شده را با SDK انجام دهید؛ سپس tools/list را فراخوانی کنید، nextCursor را دنبال کنید و با tools/call ابزار مجاز را اجرا کنید. نام، توضیحات و schema را از سرور بخوانید." : "Add a remote MCP server with Streamable HTTP in a compatible client. Use an SDK for the supported protocol lifecycle, then tools/list, following nextCursor, and tools/call. Discover names, descriptions and schemas from the server."}</p>
    <p>{fa ? "مسیر کاربر از Authorization Code همراه PKCE و رضایت استفاده می‌کند. مسیر سرویس از client_credentials استفاده می‌کند. مدیر باید کلاینت را تأیید کند؛ ثبت آزاد وجود ندارد. resource باید دقیقاً URL همان مسیر باشد. توکن و secret را منتشر نکنید." : "Delegated access uses Authorization Code with PKCE and consent. Workloads use client_credentials. Administrators provision approved clients; registration is not unrestricted. Set resource to the exact endpoint URL. Never publish tokens or secrets."}</p>
    <p>{fa ? "فهرست ابزارها مخصوص هویت، نقش و scope فعلی است. پس از ورود، تغییر مجوز یا اتصال مجدد آن را دوباره بخوانید؛ کش را بین کاربران به اشتراک نگذارید." : "Tool lists belong to the current identity, roles and scopes. Refresh after login, permission changes and reconnecting; never share cached lists across users."}</p>
    <p>{fa ? "Cursor، Claude، OpenCode و SDKهای سازگار با Remote HTTP قابل اتصال‌اند. ChatGPT به قابلیت اتصال MCP و Content Studio به کلاینت سازگار نیاز دارند. قالب تنظیمات متفاوت است؛ نمونه زیر برای Cursor است." : "Cursor, Claude, OpenCode and compatible remote HTTP SDK clients can connect. ChatGPT requires an available MCP connection feature; Content Studio requires a compatible client. Configuration formats vary; this example is for Cursor."}</p>
    <Copy value={JSON.stringify({ mcpServers: { tobe: { url: "https://2blanguage.com/mcp" } } }, null, 2)} />
    <h2 className="h3">{fa ? "ساخت مقاله، واژه و گرامر" : "Create articles, vocabulary and grammar"}</h2>
    <p>{fa ? "در مسیر عمومی، ابزار get_content_authoring_schema قالب JSON هر سه نوع محتوا را معرفی می‌کند. در مسیر سرویس، tools/list فقط ابزارهای مجاز همان کلاینت را همراه inputSchema نشان می‌دهد. درخواست زیر یک فراخوانی MCP است؛ آن را پس از initialize و با توکن سرویس به /mcp/service ارسال کنید." : "On the public endpoint, get_content_authoring_schema describes all three content inputs. On the service endpoint, tools/list returns only the client's authorized tools and inputSchema. The following MCP call requires initialization and a service token on /mcp/service."}</p>
    <Copy value={JSON.stringify({ jsonrpc: "2.0", id: 2, method: "tools/call", params: { name: "create_vocabulary_draft", arguments: { input: { word: "resilient", meaning: "تاب‌آور", level: "B2", example: "She remained resilient." } } } }, null, 2)} />
    <p>{fa ? "ساخت واژه به vocabulary.draft.write و ساخت گرامر به grammar.draft.write نیاز دارد. مدیر باید کلاینت را به نویسنده فعال پروژه متصل کند. این ابزارها همیشه پیش‌نویس می‌سازند؛ انتشار واژه و گرامر پس از بازبینی در پنل انجام می‌شود. مقاله از create_article_draft و انتشار دارای تأیید امضاشده استفاده می‌کند. مسیر محافظت‌شده هنوز برای Production فعال نیست." : "Vocabulary requires vocabulary.draft.write; grammar requires grammar.draft.write. Operators map each client to an active content author. These tools always create drafts; staff review and publish vocabulary and grammar in the panel. Articles use create_article_draft and independently signed publication approval. Protected MCP remains unavailable in Production."}</p>
    <h2 className="h3">OAuth metadata</h2>
    <Copy value="https://2blanguage.com/.well-known/oauth-protected-resource/mcp/user" />
    <Copy value="https://2blanguage.com/.well-known/oauth-protected-resource/mcp/service" />
    <Copy value="https://2blanguage.com/.well-known/oauth-authorization-server/api/mcp-identity/" />
    <nav className="flex flex-wrap gap-4"><a href="https://modelcontextprotocol.io/specification">MCP specification</a><a href="https://github.com/hamidrezafallahi/tobe-dev/blob/master/docs/mcp/CONTENT-AUTHORING.md">Content authoring contract</a><a href="https://github.com/hamidrezafallahi/tobe-dev/tree/master/docs/mcp">TOBE technical documentation</a><a href="/llms.txt">llms.txt</a></nav>
  </article></PublicShell>;
}
