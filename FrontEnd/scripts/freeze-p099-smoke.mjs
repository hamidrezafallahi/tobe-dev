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
// The current create/edit path builds one payload and chooses its verb explicitly.
assert.match(users, /:\s*\{\s*fullName:\s*form\.fullName\.trim\(\),\s*email:\s*form\.email\.trim\(\),\s*password:\s*form\.password,\s*role:\s*form\.role,\s*phone,\s*isForeignNational:[^}]*username:\s*normalizeLoginName/);
assert.match(users, /identityRequest\(form\.id\s*\?\s*`Users\/\$\{form\.id\}`\s*:\s*"Users",\s*locale,\s*body,\s*form\.id\s*\?\s*"PUT"\s*:\s*"POST"\)/);
assert.match(users, /minLength=\{[^}]*8\}/);
assert.match(users, /required=\{!form\.id\}/);
// Success and failure are reported to staff (useAction toasts).
assert.match(users, /t\("usersAdmin\.created"\)/);
assert.match(dictionary, /created: "کاربر ساخته شد"/);

console.log("P099_FREEZE_UI_OK");
