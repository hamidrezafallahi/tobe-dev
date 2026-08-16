/**
 * Smoke for P097: Developer is not Staff/Director in educational UI.
 * Run: node scripts/developer-ui-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const utils = readFileSync(join(root, "lib/utils.ts"), "utf8");
const layout = readFileSync(join(root, "components/templates/DashboardLayout.tsx"), "utf8");
const dash = readFileSync(join(root, "app/dashboard/page.tsx"), "utf8");
const features = readFileSync(join(root, "app/dashboard/features/page.tsx"), "utf8");

assert.match(utils, /hasDeveloperAccess/);
assert.match(utils, /role === "Director" \|\| role === "Staff"/);
assert.match(utils, /export function hasDirectorAccess[\s\S]{0,120}return role === "Director";/);

const staffBlock = layout.slice(layout.indexOf("staffLinks"), layout.indexOf("teacherLinks"));
assert.ok(staffBlock.length > 0, "missing staffLinks block");
assert.doesNotMatch(staffBlock, /\/dashboard\/features/);
assert.doesNotMatch(staffBlock, /\/dashboard\/session-quality/);

const devBlock = layout.slice(layout.indexOf("developerLinks"), layout.indexOf("const links"));
assert.match(devBlock, /\/dashboard\/features/);
assert.match(devBlock, /\/dashboard\/session-quality/);
assert.match(layout, /hasDeveloperAccess\(role\)/);

assert.match(dash, /hasDeveloperAccess/);
assert.match(dash, /tools\.title/);
assert.match(features, /hasDeveloperAccess/);

console.log("P097_DEVELOPER_UI_OK");
