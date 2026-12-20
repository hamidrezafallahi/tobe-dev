# IndexNow and webmaster setup

IndexNow notifies participating search engines when a public TOBE URL is added, updated, unpublished, or deleted. Google does not use IndexNow. Google discovery still depends on crawlable HTML, canonical tags, and `/sitemap.xml`.

An accepted IndexNow response (`200` or `202`) means the ping was received. It is not proof that a URL was indexed.

## Configuration

IndexNow is disabled until it is fully configured. Keep it off in development, test, and staging.

Backend:

| Setting | Purpose |
| --- | --- |
| `IndexNow:Enabled` | Master switch. Keep `false` until the key and public site URL are ready. |
| `IndexNow:Key` | Ownership key, 8–128 characters, only `A–Z`, `a–z`, `0–9`, and `-`. |
| `IndexNow:SiteUrl` | Canonical public origin, for production `https://2blanguage.com`. |
| `IndexNow:Endpoint` | Defaults to `https://api.indexnow.org/indexnow`. |

Frontend (server-only, never `NEXT_PUBLIC_`):

- `INDEXNOW_KEY` or `IndexNow__Key` must be the same value as the backend key.

Generate a key locally:

```bash
openssl rand -hex 16
```

Do not reuse another site's key, Search Console tokens, or OAuth credentials.

## Key verification

Search engines fetch `https://2blanguage.com/{key}.txt`. Next.js rewrites that path to the IndexNow key route. After deploy:

```bash
curl -fsS "https://2blanguage.com/${INDEXNOW_KEY}.txt"
```

The body must be exactly the key.

## What triggers a notification

Notifications are queued only after a successful database commit. REST, admin, and MCP writes share the same EF Core interceptors.

Public URLs are submitted for published course, class, fee, schedule, article, grammar, vocabulary, teacher, FAQ, library, announcement, and term changes. Drafts, private records, dashboard, API, and MCP URLs are not submitted. Content changes and outbox rows commit atomically in PostgreSQL. The worker claims up to 50 due rows with expiring leases, coalesces duplicate URLs within that durable batch, and submits at most 100 URLs per HTTP request. A later real edit is never suppressed by a memory-cache window. Delivery is at least once; an interrupted submission can be repeated safely.

## Search Console, Bing, and analytics

1. Prefer DNS TXT verification for Google Search Console and Bing Webmaster Tools.
2. Optional HTML meta tags: `GOOGLE_SITE_VERIFICATION` and `BING_SITE_VERIFICATION` on the frontend runtime.
3. Submit `https://2blanguage.com/sitemap.xml`.
4. TOBE now provides optional consent-based daily counters (`PUBLIC_ANALYTICS_ENABLED=false` by default), with page categories and successful placement/contact submissions only. No visitor IDs, form fields, student records, payment data or dashboard events are stored. GA4 is not installed.

Do not use Google's Indexing API for ordinary courses or articles.


## Persistence and operations

Apply `SeoAndIndexNowOutbox` before starting the new backend; see `20261220-upgrade.sql`. Pending rows survive application/container restarts because the queue is in the existing PostgreSQL database and volume. Disabled/misconfigured workers leave pending work intact. Transient errors retry indefinitely with backoff capped at one hour. Ten-minute leases are renewed before each bounded HTTP batch; expired leases are reclaimable after a crash. HTTP rejections are retained with `ErrorCode=rejected_<status>` and a completion timestamp for operator review. `SeoOps/inventory` exposes pending, retrying and rejected counts.

Back up the database before migration. Keep the queue in database backups. For retention, an operator may periodically delete only successful completed rows older than the chosen retention period; retain pending/rejected rows. Correct the key/configuration before resetting a rejected row's `CompletedAtUtc` to null and `AvailableAtUtc` to the current UTC time. Do not blanket-delete the outbox or start the backend without its migrations.

This mechanism intentionally replaces LUCA's separate Hangfire enqueue/fallback with a transactional outbox: saving a public content change without its notification record must fail atomically. No indexing HTTP request runs inside a content transaction. Raw SQL/ExecuteUpdate/ExecuteDelete content writes bypass EF SaveChanges interceptors; current public-content paths use tracked saves. Future bulk content jobs must insert matching outbox rows in their own transaction.
