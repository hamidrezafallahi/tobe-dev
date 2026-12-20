import assert from "node:assert/strict";
const origin = process.env.MCP_ORIGIN || "https://2blanguage.com";
let sequence = 0;
async function rpc(path, method, params, token, protocol) {
  const response = await fetch(origin + path, { method: "POST", headers: {
    "Content-Type": "application/json", Accept: "application/json, text/event-stream",
    ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(protocol ? { "MCP-Protocol-Version": protocol } : {}),
  }, body: JSON.stringify({ jsonrpc: "2.0", id: ++sequence, method, ...(params ? { params } : {}) }), signal: AbortSignal.timeout(30000) });
  assert.equal(response.status, 200, `${path} ${method}: HTTP ${response.status}`);
  const text = await response.text();
  const body = response.headers.get("content-type")?.includes("text/event-stream")
    ? text.split("\n").filter(line => line.startsWith("data:")).map(line => JSON.parse(line.slice(5).trim())).find(x => x.id === sequence)
    : JSON.parse(text);
  assert(body && !body.error, `${path} ${method}: JSON-RPC success required`);
  return body.result;
}
async function connect(path, token) {
  const init = await rpc(path, "initialize", { protocolVersion: "2025-11-25", capabilities: {}, clientInfo: { name: "tobe-readonly-acceptance", version: "1" } }, token);
  let cursor; const tools = [];
  do {
    const page = await rpc(path, "tools/list", cursor ? { cursor } : {}, token, init.protocolVersion);
    tools.push(...page.tools); cursor = page.nextCursor;
    assert(tools.length <= 1000, "Tool pagination bound");
  } while (cursor);
  if (path === "/mcp") {
    assert(tools.some(t => t.name === "get_content_authoring_schema"));
    assert(!tools.some(t => t.name.startsWith("get_admin_") || t.name === "audit_article_metadata"));
    const result = await rpc(path, "tools/call", { name: "get_content_authoring_schema", arguments: {} }, token, init.protocolVersion);
    assert(!result.isError, "Public schema read must succeed");
  }
  console.log(`${path}: initialize, paginated tools/list${path === "/mcp" ? ", read-only tools/call" : ""}; ${tools.length} authorized tools`);
}
await connect("/mcp");
for (const kind of ["user", "service"]) {
  const response = await fetch(`${origin}/.well-known/oauth-protected-resource/mcp/${kind}`);
  if (process.env.MCP_EXPECT_PROTECTED === "true") assert.equal(response.status, 200, `${kind} discovery`);
  console.log(`${kind} discovery: HTTP ${response.status}`);
  const token = process.env[kind === "user" ? "MCP_USER_TOKEN" : "MCP_SERVICE_TOKEN"];
  if (token) await connect(`/mcp/${kind}`, token);
}
const issuer = await fetch(`${origin}/.well-known/oauth-authorization-server/api/mcp-identity/`);
if (process.env.MCP_EXPECT_PROTECTED === "true") assert.equal(issuer.status, 200);
console.log(`OAuth issuer discovery: HTTP ${issuer.status}`);
if (process.env.INDEXNOW_KEY) {
  const key = process.env.INDEXNOW_KEY;
  const response = await fetch(`${origin}/${key}.txt`);
  assert.equal(response.status, 200, "IndexNow key endpoint");
  assert.equal(await response.text(), key, "Exact IndexNow key body");
  console.log("IndexNow key endpoint: exact body verified");
}
