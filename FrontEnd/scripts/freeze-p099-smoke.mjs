/**
 * Smoke for P099: Staff create-user sends password; no sampleUsers fallback.
 * Run: node scripts/freeze-p099-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const users = readFileSync(join(root, "app/dashboard/users/page.tsx"), "utf8");

assert.doesNotMatch(users, /sampleUsers/);
assert.match(users, /password/);
assert.match(users, /body:\s*\{\s*fullName,\s*email,\s*password,\s*role\s*\}/);
assert.match(users, /minLength=\{8\}/);
assert.match(users, /setMessage/);

console.log("P099_FREEZE_UI_OK");
