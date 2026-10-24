/**
 * Smoke: Developer is ops superuser in educational UI, and keeps Developer-only tools.
 * Run: node scripts/developer-ui-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const utils = readFileSync(join(root, "lib/utils.ts"), "utf8");
const shell = readFileSync(join(root, "components/shell/DashShell.tsx"), "utf8");
const features = readFileSync(join(root, "app/dashboard/features/page.tsx"), "utf8");
const quality = readFileSync(join(root, "app/dashboard/session-quality/page.tsx"), "utf8");

assert.match(utils, /hasDeveloperAccess/);
assert.match(utils, /role === "Director" \|\| role === "Staff" \|\| role === "Developer"/);
assert.match(
  utils,
  /export function hasDirectorAccess[\s\S]{0,160}return role === "Director" \|\| role === "Developer"/
);
assert.match(utils, /canOpenLiveSession/);

// The dashboard shell gives Developer its own navigation with the developer-only tools.
assert.match(shell, /if \(role === "Developer"\) return "dev"/);
assert.match(shell, /if \(role === "dev"\)[\s\S]{0,400}\/dashboard\/session-quality[\s\S]{0,200}\/dashboard\/features/);

assert.match(features, /hasDeveloperAccess/);
assert.match(quality, /hasDeveloperAccess/);

console.log("P097_DEVELOPER_UI_OK");
