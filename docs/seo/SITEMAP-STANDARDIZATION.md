# XML sitemap standardization

The existing Next metadata sitemap remains the sole generator at `/sitemap.xml`. No visual styling, alternate sitemap implementation, dependencies, locale URL scheme or database migration was introduced. LUCA's XML route was read as a reference for UTC timestamp normalization and image namespaces; its storefront URLs and locale alternates were not copied.

## Targeted changes

- Fresh public API reads cover all public article, grammar, course and teacher records. Vocabulary is represented by its real `/vocabulary` canonical page; words have no individual public detail routes. The existing other indexable public landing pages remain. Published FAQ pagination is complete and fresh; an upstream error fails the request instead of masquerading as an empty successful sitemap.
- Existing public DTOs now carry optional persisted `lastModified` metadata for grammar (including practice changes), course/catalog dependencies, teacher profiles/languages, FAQ and the full filtered vocabulary collection. Articles already expose actual created/published/updated timestamps. The vocabulary aggregate runs before pagination, so page size 1 does not hide older modified words.
- Zone-less EF UTC timestamps are normalized to W3C UTC values. Collection pages use the latest available real content timestamps. Static pages without a known content timestamp omit lastmod. Metadata-rule edits also contribute their actual persisted edit timestamp when the optional policy API exposes it. No request-time timestamp is emitted.
- Relevant published article thumbnails and teacher portraits use Next's existing `images` support and the Google Image Sitemap namespace. Ampersands are escaped for the pinned Next serializer; unsafe/non-HTTP image schemes are omitted.
- URL normalization and deduplication exclude drafts/private rows, invalid detail route shapes, empty/noindex FAQ pages, noindex policies, non-self canonicals, query variants and duplicate URLs. Superseded/unpublished article URLs remain excluded by the existing public API. The read-only SEO rule matcher is shared with canonical metadata when the optional SEO administration feature is installed. A 404 from its policy endpoint means that feature is absent; the existing public-page policies still apply. Other policy/API failures fail closed. The broader uncommitted SEO administration, MCP, analytics and IndexNow work is excluded from this sitemap release.
- Cookie-selected English is not a distinct URL equivalent, so no hreflang alternatives are generated. Canonical and IndexNow URL families remain unchanged.
- The generator remains force-dynamic with revalidation on every request. It caches no publication/policy inventories, so content changes need no additional sitemap invalidation hook. There is no stale-on-error fallback that retains unpublished URLs.

## Production configuration and observed response

The production Compose file mounts `docker/nginx/conf.d/production.conf` as the nginx template. Its new exact `/sitemap.xml` location proxies to the existing frontend, disables proxy caching and uses `charset utf-8` plus `charset_types application/xml`. This appends `charset=utf-8` to Next's generated `application/xml` response without replacing the body or hiding inherited server security headers. HTTP continues to redirect to the canonical HTTPS origin.

Live baseline checked on 2026-12-20: `https://2blanguage.com/sitemap.xml` returned **HTTP 200**, **Content-Type application/xml**, valid UTF-8 XML, **185 unique URLs**, zero duplicates and zero lastmod values. The baseline response headers are retained in `evidence/sitemap-live.headers`. This confirms production already routes the generated endpoint; the new dates and charset are local changes awaiting release. No deployment/reload was performed.

After releasing backend/frontend together and updating the nginx template, recreate/reload nginx through the normal deployment process, run `docker compose -f docker-compose.prod.yml exec nginx nginx -t`, and check `curl -sS -D - https://2blanguage.com/sitemap.xml`. Expect HTTP 200 and `Content-Type: application/xml; charset=utf-8`. The raw Next metadata route's framework-owned content type is `application/xml`; the production proxy adds the required charset. Keep `NEXT_PUBLIC_SITE_URL=https://2blanguage.com` at frontend build/runtime and the existing internal backend origin. Do not serve a copied static XML file.

## Minimal validation

- Backend API build: passed; only the existing unread auditLog parameter warning.
- `dotnet test BackEnd/Tests --no-restore --filter FullyQualifiedName~SitemapMetadataTests`: 1 passed. Verifies actual persisted course/grammar dates and vocabulary metadata excluding drafts.
- `npx tsc --noEmit --incremental false`: passed.
- `node FrontEnd/scripts/sitemap-regression.mjs`: passed against the actual generator and installed Next XML serializer. Covers stable real dates, UTC, image namespace/escaping, no hreflang, publication/noindex/canonical filters, deduplication, fresh reads and upstream failures.
- Generated XML and live production XML were parsed with Python's standard XML parser.
- Production Compose validation and static nginx routing/charset/cache assertions: passed. Runtime nginx -t and verification of the released response remain deployment-host checks.

To emit regression XML for independent parsing, set `SITEMAP_XML_OUTPUT` when running the script. Existing user work and the pre-existing public key file were preserved.
