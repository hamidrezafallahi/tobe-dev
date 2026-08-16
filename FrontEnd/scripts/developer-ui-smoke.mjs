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
const layout = readFileSync(join(root, "components/templates/DashboardLayout.tsx"), "utf8");
const features = readFileSync(join(root, "app/dashboard/features/page.tsx"), "utf8");

assert.match(utils, /hasDeveloperAccess/);
assert.match(utils, /role === "Director" \|\| role === "Staff" \|\| role === "Developer"/);
assert.match(
  utils,
  /export function hasDirectorAccess[\s\S]{0,160}return role === "Director" \|\| role === "Developer"/
);
assert.match(utils, /canOpenLiveSession/);

assert.match(layout, /hasStaffAccess\(role\)/);
assert.match(layout, /hasDirectorAccess\(role\)/);
assert.match(layout, /hasDeveloperAccess\(role\)/);
assert.match(layout, /\/dashboard\/features/);
assert.match(layout, /developerOnly/);

assert.match(features, /hasDeveloperAccess/);

console.log("P097_DEVELOPER_UI_OK");
