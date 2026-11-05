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
const dictionary = readFileSync(join(root, "lib/i18n/dict/dash2.ts"), "utf8");

assert.doesNotMatch(users, /sampleUsers/);
assert.match(users, /password/);
// Create sends the initial password with the account fields.
assert.match(users, /run\("Users", "POST", \{[^}]*email:[^}]*password: form\.password,[^}]*role: form\.role/);
assert.match(users, /minLength=\{[^}]*8\}/);
assert.match(users, /required=\{!form\.id\}/);
// Success and failure are reported to staff (useAction toasts).
assert.match(users, /t\("usersAdmin\.created"\)/);
assert.match(dictionary, /created: "کاربر ساخته شد"/);

console.log("P099_FREEZE_UI_OK");
