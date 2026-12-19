import PublicShell from "@components/shell/PublicShell";
import { JsonLd } from "@components/site/blocks";
import { siteBaseUrl } from "@lib/api";
import { getI18n } from "@lib/i18n/server";
import Copy from "./Copy";

export const metadata = {
  title: "TOBE MCP",
  description: "Public remote MCP for published TOBE educational content, plus documented protected resources.",
  alternates: { canonical: "/developers/mcp" },
};

export default async function Page() {
  const { locale } = await getI18n();
  const fa = locale === "fa";
  return (
    <PublicShell>
      <JsonLd
        data={{
          "@context": "https://schema.org",
          "@type": "WebPage",
          name: "TOBE MCP",
          url: `${siteBaseUrl}/developers/mcp`,
        }}
      />
      <article className="mx-auto max-w-4xl px-4 py-10 space-y-6">
        <h1 className="h1">{fa ? "اتصال ایجنت‌ها به MCP توبی" : "Connect agents to TOBE MCP"}</h1>
        <p>
          {fa
            ? "محتوای عمومی آموزشی برای بازدیدکنندگان و خزنده‌های جستجو بدون ورود یا افزونه در HTML سایت در دسترس است. کلاینت سازگار MCP باید سرور را جداگانه کشف و پیکربندی کند."
            : "Published educational pages are available to visitors and search crawlers as ordinary HTML, without login or a plugin. A compatible MCP client must discover and configure the server separately."}
        </p>
        <p>
          {fa
            ? "فعال‌سازی Production برای MCP عمومی با پیکربندی صریح انجام می‌شود. مسیرهای محافظت‌شده فقط پس از پیش‌نیازهای کامل و تأیید اپراتور روشن می‌شوند و در غیر این صورت خاموش می‌مانند."
            : "Public MCP production activation uses explicit configuration. Protected resources stay off unless every prerequisite and operator approval is in place."}
        </p>
        {(
          [
            ["", "عمومی؛ بدون ورود", "Public; anonymous published content"],
            ["/user", "کاربر؛ OAuth و رضایت کاربر", "Delegated; OAuth and user consent"],
            ["/service", "سرویس؛ کلاینت تأییدشده", "Workload; approved client"],
          ] as const
        ).map(([suffix, persian, english]) => (
          <section key={suffix}>
            <h2 className="h3">{fa ? persian : english}</h2>
            <Copy value={`https://2blanguage.com/mcp${suffix}`} />
          </section>
        ))}
        <p>
          {fa
            ? "در کلاینت سازگار، Remote MCP با انتقال Streamable HTTP اضافه کنید. initialize را اجرا کنید، سپس tools/list را فراخوانی کنید، nextCursor را دنبال کنید و با tools/call ابزار مجاز را اجرا کنید. فهرست ابزارها همان موجودی مجاز فراخواننده است."
            : "Add a remote MCP server with Streamable HTTP in a compatible client. Run initialize, then tools/list, follow nextCursor, and use tools/call. tools/list returns the current caller-authorized inventory."}
        </p>
        <p>
          {fa
            ? "مسیر کاربر از Authorization Code همراه PKCE S256 و رضایت استفاده می‌کند. مسیر سرویس از client_credentials استفاده می‌کند. مدیر باید کلاینت را تأیید کند. resource باید دقیقاً URL همان مسیر باشد."
            : "Delegated access uses Authorization Code with S256 PKCE and consent. Workloads use client_credentials. Administrators provision approved clients. Set resource to the exact endpoint URL."}
        </p>
        <p>
          {fa
            ? "Cursor و SDKهای سازگار با Remote HTTP قابل اتصال‌اند. ChatGPT یا هر عامل دیگری به‌صورت خودکار همه سرورهای MCP اینترنت را اضافه نمی‌کند."
            : "Cursor and compatible remote HTTP SDKs can connect. ChatGPT and arbitrary agents do not automatically add every MCP server on the internet."}
        </p>
        <Copy value={JSON.stringify({ mcpServers: { tobe: { url: "https://2blanguage.com/mcp" } } }, null, 2)} />
        <h2 className="h3">{fa ? "کشف ابزار" : "Tool discovery"}</h2>
        <p>
          {fa
            ? "نام ابزارها را از tools/list بخوانید. مسیر عمومی فقط محتوای منتشرشده را برمی‌گرداند. ابزار get_content_authoring_schema قالب پیش‌نویس را مستند می‌کند و دسترسی نوشتن نمی‌دهد."
            : "Read tool names from tools/list. The public endpoint returns published content only. get_content_authoring_schema documents draft input shapes and does not grant write access."}
        </p>
        <h2 className="h3">OAuth metadata</h2>
        <Copy value="https://2blanguage.com/.well-known/oauth-protected-resource/mcp/user" />
        <Copy value="https://2blanguage.com/.well-known/oauth-protected-resource/mcp/service" />
        <Copy value="https://2blanguage.com/.well-known/oauth-authorization-server/api/mcp-identity/" />
        <nav className="flex flex-wrap gap-4">
          <a href="https://modelcontextprotocol.io/specification">MCP specification</a>
          <a href="/llms.txt">llms.txt</a>
        </nav>
      </article>
    </PublicShell>
  );
}
