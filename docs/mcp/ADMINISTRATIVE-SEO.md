# Administrative educational SEO MCP

The seven reports are exposed only on `/mcp/service`. `/mcp` stays anonymous published-content discovery, and `/mcp/user` retains the existing delegated-user scope, consent, role and session boundaries.

Every administrative invocation requires the existing validated workload token, exact service resource audience, active/current workload client grant, `articles.read`, and `AgentInterface:AdministrativeSeoClients:<workload-id>=true`. Discovery and execution both check admission; execution checks again after report work. Health additionally requires `AdministrativeSeoProbeClients:<workload-id>` and analytics additionally requires `AdministrativeAnalyticsClients:<workload-id>`. These flags do not create an OAuth client or grant scopes. IDs retain the required `workload-` prefix.

| Tool | Arguments | Behavior |
| --- | --- | --- |
| `get_admin_seo_inventory` | none | Public educational counts and pending/retrying/rejected outbox totals |
| `audit_article_metadata` | `take=20`, 1–30 | Weak published-article titles/descriptions; no drafts |
| `list_article_refresh_candidates` | `staleDays=90`, 7–730; `take=20`, 1–30 | Public articles ordered by last actual edit |
| `suggest_article_internal_links` | `articleId`, positive; `take=8`, 1–30 | Published articles ranked by shared tags, plus public course candidates; suggestions only |
| `list_admin_seo_settings` | `take=20`, 1–30 | Bounded metadata rules, read only |
| `check_admin_seo_health` | none | Fixed canonical HTTPS endpoints, redirects disabled, no caller URLs or response bodies |
| `get_admin_analytics_summary` | `days=30`, 1–90 | Daily UTC totals and previous period, without event/visitor records |

Example `tools/call` parameters:

```json
{"name":"suggest_article_internal_links","arguments":{"articleId":42,"take":8}}
```

All tools are read only. The existing article authoring/publishing approvals are unchanged. Metadata editing remains behind the Director/Developer REST API and dashboard; it is not exposed as an MCP write tool. Reports have a 64 KiB response bound. Revocation removes tools from discovery and prevents cached invocation. A tool removed from a stateless session can return the protocol's unknown-tool error rather than a report envelope.

REST administration: `GET/PUT /api/SeoSettings`, `DELETE /api/SeoSettings/{id}`, and `GET /api/SeoOps/{inventory|metadata|education-metadata|refresh|links|settings|health}`. These require the existing Director/Developer web identity; workload OAuth tokens do not become web sessions. Public `SeoSettings/public?path=...` and `SeoSettings/sitemap` expose only public metadata policies, never protected data. `GET /api/PublicAnalytics?days=30` is also Director/Developer only.

Use `npm run test:mcp` from FrontEnd after deployment. Optional `MCP_USER_TOKEN` and `MCP_SERVICE_TOKEN` are read only from the operator environment and never printed. Set `MCP_EXPECT_PROTECTED=true` only when OAuth has been provisioned; otherwise protected endpoints intentionally remain unavailable. Never paste credentials into source or command logs.
