# MCP discovery and content authoring

Current source contract. Earlier B-MCP stage notes are historical. The server uses the existing official .NET MCP SDK and Streamable HTTP; no alternative REST API or proprietary agent plugin was added.

## Connection and discovery

- Public published content and schema documentation: `https://<configured-origin>/mcp`.
- Approved service writes: `https://<configured-origin>/mcp/service`, with resource-bound OAuth client credentials.
- Human delegated educational reads: `/mcp/user`, with existing consent/PKCE/scopes.

An LLM needs an MCP-capable host/SDK; the model alone cannot connect. Configure a remote HTTP server in that host. Initialize using the protocol version negotiated by the existing SDK, send `notifications/initialized`, then call `tools/list` and follow `nextCursor`. Each tool carries its name, description, annotations and JSON `inputSchema`. Invoke `tools/call` with that exact schema. Refresh discovery after identity/grant changes. Never share protected discovery caches across users.

`GET /developers/mcp` and `/llms.txt` explain discovery. `docs/mcp/server.json` is a registry manifest candidate, not proof of registry publication or a live server. No registry submission was made.

Any anonymous MCP client can inspect input documentation without acquiring write access:

```json
{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_content_authoring_schema","arguments":{}}}
```

This read-only tool exports schemas from the same C# input records used by the tools, including nested article translations. Actual authorized `tools/list` remains authoritative for availability. These are MCP JSON-RPC requests, not ordinary REST POST bodies.

## Tools and permissions

| Tool | Endpoint | Required scope | Effect |
| --- | --- | --- | --- |
| `get_content_authoring_schema` | `/mcp` | anonymous | Documentation for all three draft inputs |
| `create_article_draft` | `/mcp/service` | `articles.draft.write` | Existing durable, idempotent Studio draft workflow |
| `publish_article` | `/mcp/service` | `articles.publish` | Existing independently signed approval workflow |
| `create_vocabulary_draft` | `/mcp/service` | `vocabulary.draft.write` | Unpublished vocabulary through existing command/validation |
| `create_grammar_draft` | `/mcp/service` | `grammar.draft.write` | Unpublished Markdown grammar lesson through existing command/validation |

All workload tokens also require the existing `articles.read` admission scope, the exact service resource audience, a provisioned confidential client, its current grant and an enabled client marker. There is no unrestricted client registration. A read-only token cannot discover or call write tools. Production authorization guards remain intact.

Vocabulary/grammar use the existing course/content language catalog and existing author permissions; they do not create an alternate content store. Their inputs do not accept publication state, author identity, HTML or file paths. Unknown properties are rejected. The server forces unpublished state even for staff authors. Staff use the existing panel to review and publish. These new writes are **not idempotent operations**: duplicate word/language or grammar slug is rejected by the existing handlers, not returned as a successful retry receipt. On an uncertain network result, inspect the staff draft list before retrying.

### Vocabulary

Send to the authenticated service endpoint after initialization:

```json
{
  "jsonrpc": "2.0", "id": 3, "method": "tools/call",
  "params": {
    "name": "create_vocabulary_draft",
    "arguments": { "input": {
      "word": "resilient", "meaning": "تاب‌آور", "level": "B2",
      "ipa": "/rɪˈzɪliənt/", "example": "She remained resilient.", "partOfSpeech": "adjective"
    }}
  }
}
```

Optional `languageId` must refer to an existing content language; omission uses the existing English default. Discover IDs with public `list_content_languages` or `get_content_language`. Word/meaning are required; CEFR is validated by the existing domain. Length limits: word 200, meaning 2000, example 4000, with any stricter existing domain limits still applying.

### Grammar

```json
{
  "jsonrpc": "2.0", "id": 4, "method": "tools/call",
  "params": {
    "name": "create_grammar_draft",
    "arguments": { "input": {
      "title": "Present perfect", "slug": "present-perfect",
      "summary": "کاربرد حال کامل", "level": "B1",
      "contentMd": "## Structure\nSubject + have/has + past participle.\n\nI have finished."
    }}
  }
}
```

Optional `languageId` and `relatedCourseId` refer to existing catalog records. Discover courses with `list_courses`. Required fields cannot be blank. Title/slug maximum 200, summary 4000, Markdown 60000 characters, subject to existing domain rules. The default grammar creation surface intentionally excludes PDF files and practice answer data.

### Articles

Discover `create_article_draft` on the service endpoint, or inspect its exported schema using `get_content_authoring_schema`. The top-level arguments are **`request`**, not `input`:

```json
{
  "request": {
    "idempotency_key": "draft-unique-operation-id",
    "input": {
      "protocol": "content-article-v2", "status": "draft", "slug": "learning-resilience",
      "content_id": "content-unique-id", "revision": 1,
      "intent_id": "intent-unique-id",
      "content_hash": "REPLACE_WITH_64_LOWERCASE_HEX_DIGEST",
      "translations": { "fa": {
        "title": "یادگیری پایدار", "intro": "<p>مقدمه</p>",
        "body": "<p>متن مقاله</p>", "conclusion": "<p>جمع‌بندی</p>",
        "excerpt": "خلاصه مقاله", "meta_description": "توضیح کوتاه مقاله", "meta_keywords": "یادگیری"
      }, "en": null }
    }
  }
}
```

The digest placeholder is not a valid submission; supply the upstream content artifact's real SHA-256 metadata, unique identifiers and an immutable operation key. Existing Studio normalization accepts a strict well-formed HTML subset and converts it to the storefront's Markdown. Publication is a separate tool with a destination-bound signed approval and immutable receipt; do not fabricate approval fields. See the existing Studio implementation and B-MCP-07 lifecycle contract for signing/canonicalization.

## Operator configuration

Writing is disabled by default. Configure the **backend process** (adding variables only to a Compose `.env` does not inject them into a container):

```dotenv
AgentInterface__ContentAuthoringEnabled=true
AgentInterface__ContentAuthors__workload-content-agent=EXISTING_ACTIVE_AUTHOR_USER_ID
```

The mapped user must be an active Teacher, Staff, Director or Developer with an active role and no required password change. The agent cannot choose or override the user ID. Discovery and every invocation revalidate this mapping and the OAuth workload policy. Existing command authorization is also retained.

Provision the client using the existing operator workflow (`--mcp-identity-operation create`) and include explicitly granted scopes:

```dotenv
McpIdentity__Provision__Scopes__0=articles.read
McpIdentity__Provision__Scopes__1=vocabulary.draft.write
McpIdentity__Provision__Scopes__2=grammar.draft.write
```

For article drafts, retain `AgentInterface__StudioArticlesEnabled=true`, `StudioArticles__Authors__<client>=<active-author-id>`, the existing Studio origin/profile configuration, and explicitly grant `articles.draft.write`. Publication additionally requires its existing opt-ins, `articles.publish` and independently configured approval public keys. Neither the new feature nor a client-supplied value grants publication.

Base OAuth prerequisites remain: `McpIdentity__Enabled=true`, `AgentInterface__ServiceEnabled=true`, exact `AgentInterface__PublicOrigin` and `McpIdentity__Issuer`, independent `ConnectionStrings__McpIdentity`, reviewed identity migrations and `McpIdentity__WorkloadClients__<client>=true`. Staging requires separate valid signing/encryption RSA certificates. Follow the existing workload provisioning guide for secret delivery and grant revocation.

## Production and verification

Protected OAuth is still explicitly restricted by `McpOAuthHosting` to Development/Staging; `ProductionEnabled` does not bypass this guard. This change completes the local content tool adapters/discovery, not a production OAuth release. Public HTTPS/proxy setup, protected production approval, identity database/certificates/client provisioning and remote acceptance are still required. Credentials and real content publication were not exercised.

Focused tests use the official MCP client to discover schemas, create actual unpublished vocabulary/grammar through existing handlers, reject duplicates/invalid fields/identity and publication injection, and hide tools after scope/mapping/account/feature changes. Real workload OAuth and delegated consent tests run against a disposable loopback PostgreSQL instance; see `.artifacts/mcp-authoring-postgres-tests.log` for the latest result. Offline release behavior is tested separately; no image push or server deployment is part of these checks.

Verified locally in this change: **16 selected MCP tests passed, zero failed/skipped**, including PostgreSQL-backed workload token/new-scope exchange and delegated consent. The fixture PostgreSQL container was removed. Frontend TypeScript and the offline release contract passed; production container builds, Docker Hub pushes and SSH deployment were not executed.

Protocol reference: [MCP tools](https://modelcontextprotocol.io/specification/2025-11-25/server/tools).
