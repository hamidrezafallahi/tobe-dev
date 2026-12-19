# TOBE AI search, MCP, IndexNow and JSON-LD — implementation report

Date: 2026-12-19  
Target: https://2blanguage.com  
Writable trees: `E:\fallahi\tobe-dev`, `E:\fallahi\tobe-prod`  
LUCA used only as a read-only reference. No LUCA files were modified.

This report separates **source-complete** work from **production-verified** work. Production was not deployed. External webmaster registration, IndexNow activation, and live MCP acceptance were not performed.

## 1. Initial audit vs historical findings

Verified against the current local checkouts, not GitHub mirrors.

| Area | Historical lead | Current local source | Live production (2026-12-19) |
| --- | --- | --- | --- |
| Public MCP code | Present, Production opt-in | Confirmed in `AgentInterfaceHosting.AddPublic` | `POST https://2blanguage.com/mcp` returns Next.js HTML 404 |
| Protected OAuth | Development/Staging only | Confirmed hard guard in `McpOAuthHosting.AddWorkload` | Metadata URLs also return frontend HTML 404 |
| Nginx MCP location | Historical prod missing; later local template added | Local `tobe-prod/docker/nginx/conf.d/production.conf` already had the MCP regex | Installed nginx is still sending `/mcp` to the frontend |
| Compose MCP env | Historical compose had no MCP env | Confirmed: no `AgentInterface__*` / `McpIdentity__*` injection | Not inspected on the VPS |
| robots/sitemap/llms.txt/MCP docs | Reported present | Confirmed and live | Live robots, sitemap, `/developers/mcp`, `/llms.txt` succeed |
| JSON-LD | Historical SEO worklog stale | Partial JSON-LD already on home, catalog, articles, grammar, FAQ, teachers | Course detail had no Course JSON-LD |
| IndexNow | Missing | Missing before this change | No key file |
| Origin | `https://2blanguage.com` live | Frontend uses `NEXT_PUBLIC_SITE_URL`; `.env.example` still had `hamidrezafallahi.ir` | Live canonical host is `2blanguage.com` |

Public educational HTML is already largely server-rendered. Locale is cookie-driven (`li_locale`); crawlers without a cookie receive Persian. No `/fa` `/en` routes were added.

## 2. Completion matrix

| Requirement | Status |
| --- | --- |
| Public MCP production activation path in source | Source complete; live blocked until images + nginx + flags are deployed |
| Protected MCP fail-closed production opt-in | Source complete; remains disabled by default |
| Production ingress template | Local source already routed MCP; this change adds safe logs, identity path logging, Compose env |
| Public HTML / robots / sitemap / metadata | Improved in source; live still on currently deployed images |
| Education JSON-LD | Course, CourseInstance, Offer, schedule/library/contact/MCP pages added |
| Public fees/schedule | Existing `/courses`, `/courses/{id}`, `/schedule` reused; no new fee engine |
| IndexNow | Implemented, disabled by default |
| Webmaster/analytics guide | Added; GA4 not present and not newly installed |
| LUCA unchanged | Confirmed |

## 3. Modified and new paths

### tobe-dev

- `BackEnd/Api/AgentInterface/AgentInterfaceHosting.cs` — allow the canonical MCP Origin; reject unexpected origins
- `BackEnd/Api/AgentInterface/McpOAuthHosting.cs` — replace the unconditional Production denial with explicit `AgentInterface:ProductionEnabled` + `McpIdentity:ProductionEnabled`
- `BackEnd/Api/Program.cs` — trust forwarded headers only from loopback/private Docker networks; register IndexNow hosted dispatcher
- `BackEnd/Api/Security/InternalNetworks.cs` — trusted proxy ranges
- `BackEnd/Api/appsettings.json` — IndexNow defaults, disabled
- `BackEnd/Application/Common/IndexNow/*`, `IIndexNowNotifier.cs`
- `BackEnd/Infrastructure/Services/IndexNow*.cs`
- `BackEnd/Infrastructure/Persistence/IndexNowSaveChangesInterceptor.cs`
- `BackEnd/Infrastructure/DependencyInjection.cs`
- `BackEnd/Tests/IndexNowTests.cs`, `McpOAuthTests.cs`
- Frontend SEO/JSON-LD/library SSR/MCP docs/llms.txt/IndexNow key route/robots/sitemap
- `docs/seo/INDEXNOW.md`
- this report

### tobe-prod

- `docker/nginx/nginx.conf` — `mcp_safe` log format
- `docker/nginx/conf.d/production.conf` — MCP Content-Type/forwarded host, MCP/OAuth safe logs, dedicated `/api/mcp-identity/` location
- `docker-compose.prod.yml` — optional `.env.mcp`, identity cert mount, IndexNow/verification frontend env
- `.env.example` — canonical host `2blanguage.com`; IndexNow/webmaster placeholders
- `.env.mcp.example` — disabled-by-default backend MCP/IndexNow flags
- `.gitignore`, `deploy.sh`, `README.md`

LUCA repositories were not modified.

## 4. MCP routes, flags, tools, and why production is unreachable

Public routes:

- `https://2blanguage.com/mcp`
- `https://2blanguage.com/mcp/user`
- `https://2blanguage.com/mcp/service`
- `https://2blanguage.com/.well-known/oauth-protected-resource/mcp/user`
- `https://2blanguage.com/.well-known/oauth-protected-resource/mcp/service`
- `https://2blanguage.com/.well-known/oauth-authorization-server/api/mcp-identity/`
- Issuer `https://2blanguage.com/api/mcp-identity/`

Flags actually used:

- Public: `AgentInterface:Enabled`, `AgentInterface:ProductionEnabled`, `AgentInterface:PublicOrigin`
- Protected: `AgentInterface:ServiceEnabled`, `AgentInterface:UserEnabled`, `McpIdentity:Enabled`, `McpIdentity:ProductionEnabled`, `McpIdentity:Issuer`, certificate paths/passwords, `ConnectionStrings:McpIdentity`

Public tools observed in existing acceptance tests: `get_article`, `get_content_authoring_schema`, `get_content_language`, `get_current_announcement`, `get_grammar_lesson`, `get_teacher`, `list_content_languages`, `list_course_classes`, `list_courses`, `list_faqs`, `list_grammar_lessons`, `list_public_library`, `list_teachers`, `search_articles`, `search_vocabulary`. Placement handoff tools appear only when `AgentInterface:PlacementEnrollmentEnabled` is true.

Transport remains the official SDK, stateless Streamable HTTP.

**Proven live cause:** `POST /mcp` and the protected-resource metadata URL return `Content-Type: text/html` and the Next.js not-found page. The request never reached the backend MCP pipeline. The currently installed production nginx is not applying the local MCP backend location.

**Additional source causes that would still block MCP after nginx is fixed, until operators activate them:**

- Production Compose previously did not inject MCP flags, so the backend would not map `/mcp`.
- Forwarded HTTPS was accepted only from configured `ReverseProxy:KnownProxies`; an empty list would make `Request.IsHttps` false behind Docker nginx and the MCP guard would return 403.

These last two are source/config findings. They were not observed on the live backend because nginx never forwarded `/mcp`.

Protected production remains off unless both production flags, certificates, separate identity database, and exact issuer are present. Incomplete protected config fails closed.

## 5. JSON-LD, canonical, localization, fees

Canonical host: `https://2blanguage.com`. Single URL per page; no fictitious hreflang.

JSON-LD now includes:

- Home: `EducationalOrganization`, `WebSite` (existing)
- `/courses`: `ItemList` of `Course`
- `/courses/{id}`: `Course`, `CourseInstance`, `Offer` when a public fee exists
- `/schedule`: `CollectionPage` + `ItemList`
- Articles: `BlogPosting` (existing)
- Grammar: `LearningResource` (existing)
- FAQ: `FAQPage` when questions exist (existing)
- Teachers: `Person` (existing)
- Contact: `ContactPage`
- Library: `CollectionPage` of public items
- `/developers/mcp`: `WebPage`

Fees remain the existing public course/class amounts. Default stored currency is IRR. If a value is IRT/toman, JSON-LD converts once to IRR (`1 toman = 10 rial`). No new fee page was created because `/courses` and `/schedule` already publish public tuition and availability.

Public pages keep existing revalidation windows. Catalog outages still fail honestly rather than publishing an empty sitemap.

`/vocabulary/practice` is noindex and removed from the sitemap. Dashboard layout is noindex.

## 6. IndexNow

Events are collected from EF Core `SaveChanges` and dispatched only after commit. Rollback emits nothing.

Covered public changes: courses, classes, schedules/occurrences, fee plans, terms, articles (including slug/unpublish), grammar, vocabulary, content languages, teacher profiles, FAQs, public library items, announcement bars.

Transport: official HTTPS IndexNow POST, allowlisted endpoint, production-only enable flag, in-memory bounded queue, retry with backoff, 2-minute duplicate window. Crash can lose queued notifications; recovery is sitemap recrawl plus a later public edit.

Key file: `https://2blanguage.com/{key}.txt` via Next rewrite to `/indexnow-key/{key}`. Frontend and backend keys must match.

## 7. Focused validation

| Check | Result |
| --- | --- |
| Backend `dotnet build` Api | Passed |
| Frontend `npm run build` | Passed after removing stale `.next/dev/types` from an older tree |
| Focused tests: IndexNow + public MCP + production OAuth denial | Passed, 11 tests |
| Compose / `nginx -t` | Not run: Docker CLI is not available on this machine |
| Live raw HTML / JSON-LD after this source change | Not run: images were not rebuilt or deployed |
| Live MCP initialize/list/call | Failed on current production: frontend HTML 404 |
| Protected MCP live acceptance | Blocked: not enabled, and ingress currently misses the backend |
| IndexNow live submission | Not run: disabled, no key, no deployment |
| LUCA unchanged | Confirmed by clean git status |

## 8. Explicit answers

1. **Does luca-prod need any change for this TOBE task?** No.
2. **Which tobe-prod Nginx/Compose and app changes are required or already present? Why is MCP unreachable?**  
   Local nginx already contained the MCP regex before this task. Live production still returns the Next.js 404 for `/mcp`, so the installed ingress is not the local template. Compose previously lacked MCP/IndexNow env injection; that wiring is now in source. After deploy, operators must still enable public MCP flags. Protected MCP stays off until its separate production gate is fully provisioned.

## 9. Operator activation (not executed)

Use real image SHAs from the existing workflow. Do not invent tags.

```bash
# VPS, /opt/tobe-prod
cp .env.mcp.example .env.mcp
chmod 600 .env.mcp
# set AgentInterface__Enabled=true
# set AgentInterface__ProductionEnabled=true
# set AgentInterface__PublicOrigin=https://2blanguage.com/
# leave ServiceEnabled/UserEnabled/McpIdentity false until protected provisioning is complete

./deploy.sh backend <backend-sha>
./deploy.sh frontend <frontend-sha>
./deploy.sh nginx
```

Public verification after deploy:

```bash
curl -fsS https://2blanguage.com/health
curl -sS -D - -o /tmp/mcp.txt -X POST https://2blanguage.com/mcp \
  -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  --data '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"ops","version":"0"}}}'
# Expect MCP JSON/SSE, not Next.js HTML.
curl -fsS https://2blanguage.com/robots.txt
curl -fsS https://2blanguage.com/sitemap.xml
curl -fsS "https://2blanguage.com/${INDEXNOW_KEY}.txt"
```

Protected activation is a separate step: create `.mcp-secrets/identity` with uid 1654, distinct signing/encryption certificates, a separate MCP identity database, reviewed identity migration, then set `McpIdentity__Enabled=true`, `McpIdentity__ProductionEnabled=true`, `AgentInterface__ServiceEnabled=true`, and optionally `AgentInterface__UserEnabled=true`.

Rollback: redeploy the previous image SHAs with `./deploy.sh rollback`, restore the previous nginx template, and set MCP/IndexNow flags back to false.

IndexNow `200`/`202` is a receipt, not proof of indexing. Google still depends on crawlable HTML, sitemap, and Search Console.
