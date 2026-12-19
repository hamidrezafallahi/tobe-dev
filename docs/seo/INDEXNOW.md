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

Public URLs are submitted for published course, class, fee, schedule, article, grammar, vocabulary, teacher, FAQ, library, announcement, and term changes. Drafts, private records, dashboard, API, and MCP URLs are not submitted. Duplicate URLs are collapsed within a short window.

## Search Console, Bing, and analytics

1. Prefer DNS TXT verification for Google Search Console and Bing Webmaster Tools.
2. Optional HTML meta tags: `GOOGLE_SITE_VERIFICATION` and `BING_SITE_VERIFICATION` on the frontend runtime.
3. Submit `https://2blanguage.com/sitemap.xml`.
4. GA4 is not installed in this source tree. If analytics is added later, keep it opt-in and never send student PII, tokens, payment data, or dashboard events.

Do not use Google's Indexing API for ordinary courses or articles.
