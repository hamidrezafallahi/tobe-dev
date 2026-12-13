# B-MCP-07A — Tobe Studio article workload candidate

## Scope and status
B-MCP-06 PR #26 passed both CI runs (49106085486, 49106085510) but was still open when this independent content branch was created from master cdc96aa645e531bd4ebbe96a0a71ae22b859724c. No merge/deploy. The candidate implements the base frozen four-tool contract from Luca, not extended revision/lifecycle/media tools.

- /mcp/service only; opt-in AgentInterface:StudioArticlesEnabled, existing workload identity and exact audience, current client grant and per-tool scope.
- content_health / get_operation_status: articles.read; create_article_draft: articles.draft.write; publish_article: articles.publish. Frozen content-article-mcp-v1 structured envelope and content-article-v2 DTOs; no generic dispatch.
- Existing Article domain/table, one atomic SaveChanges for content and receipt. Nullable receipt columns and unique indexes (client/draft key, client/publish key, client/content/revision, client/approval ID); publish key concurrency token; repeat exact key/request returns receipt. Conflict requires reconciliation with original key, never new key. Ordinary articles unchanged. Imported articles blocked from standard REST update/delete and tag edits, so a staff editor cannot bypass approval. No emergency retirement path in this candidate: must be implemented in a subsequent lifecycle stage before production activation.
- HTML subset from Luca adapted to approved local Tobe routes and converted to existing Markdown renderer format. Server hashes actual stored content; no remote assets. No media or tags through this profile.
- Signed content-approval-v2 RSA SHA-256 PKCS#1 canonical newline sequence, exact MCP resource and canonical public article URL, client, article, revision, intent, hashes, keys, version, approval ID, approver, policy, timestamps, key ID. Independent configured public key and author, max 120s expiry, no v1 fallback. Feature and publication flags default off.
- Config: AgentInterface:StudioArticlesEnabled; StudioArticles:PublishEnabled; StudioArticles:PublicOrigin (HTTPS site origin); StudioArticles:Authors:<client> (existing active author id); StudioArticles:ApprovalKeys:<client>:KeyId and :PublicKeyPem. Existing MCP OAuth setup/allowlist unchanged. No secrets committed.
- Migration 20261213150000_StudioArticleIntegration adds nullable fields; rollback refuses if imported receipts exist on PostgreSQL. Real PostgreSQL migration/CI and live ingress not yet verified.

## Explicit interoperability blockers
Studio master packages/connectors/cms/src/mcp-profile.ts currently pins issuer /api/service-identity/, but Tobe is /api/mcp-identity/. Studio content-v2.ts pins /fa/blog/{slug} for approval URL and receipt, but Tobe's canonical route is /articles/{slug}. Do not spoof either, do not accept signatures for Luca's URL, do not loosen validation to arbitrary caller URLs. Next stage 07B must add an operator-approved website-specific binding/profile to Studio, covering issuer, metadata, token endpoint, exact public path and immutable approval destination; preserve existing Luca profile and no fallback. Node SDK cross-runtime test with actual Tobe article/identity storage required.
Editing imported drafts or replacing published revisions requires separate immutable revision/lifecycle and emergency unpublish contracts; not implemented. Studio currently allows only four base tools, so do not silently add extended discovery. No production acceptance or claim that Studio can already publish to Tobe.

## Tests
Focused SQLite real school handlers and RSA signing test, draft invisibility, replay, foreign lookup, wrong URL, REST bypass and publication receipt; existing real OAuth PostgreSQL SDK test adds read-only tool inventory with feature toggle. New CI pending.

## CI follow-up — release migration inventory
Keep the historical 56-migration fixture unchanged. The exact release tail now includes StudioArticleIntegration, restored identity fixtures upgrade to the new head, and the isolated PostgreSQL release rehearsal checks legacy article preservation, all 13 nullable receipt columns, four unique indexes, rollback rejection with a synthetic receipt, safe rollback after removing only fixture rows, and original identity history. Model drift remains a separate fatal gate. CI pending.
