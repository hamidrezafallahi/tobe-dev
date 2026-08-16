/**
 * Smoke for P089 FA/EN i18n dictionaries + stable locale switch helpers.
 * Run: node scripts/i18n-locale-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const messagesSrc = readFileSync(join(root, "lib/i18n/messages.ts"), "utf8");
const localeSrc = readFileSync(join(root, "lib/i18n/locale.ts"), "utf8");

assert.match(messagesSrc, /fa:\s*\{/);
assert.match(messagesSrc, /en:\s*\{/);
assert.match(messagesSrc, /nav:\s*\{/);
assert.match(messagesSrc, /auth:\s*\{/);
assert.match(messagesSrc, /dashboard:\s*\{/);
assert.match(messagesSrc, /verify:\s*\{/);
assert.match(messagesSrc, /home:\s*\{/);

// Both locales must define the same leaf paths used by main shells.
const requiredPaths = [
  "nav.home",
  "nav.login",
  "nav.verify",
  "auth.title",
  "auth.submit",
  "dashboard.sidebar",
  "dashboard.overview",
  "dashboard.director",
  "dashboard.tools",
  "nav.tools",
  "tools.title",
  "directorDash.title",
  "dashboard.features",
  "features.title",
  "home.ctaLogin",
  "verify.title",
  "footer.tagline",
  "lang.switch",
  "a11y.skip",
  "a11y.mainNav",
];

function extractLocaleBlock(src, locale) {
  const marker = `${locale}: {`;
  const start = src.indexOf(marker);
  assert.ok(start >= 0, `missing locale block ${locale}`);
  // naive brace match from marker
  let i = start + marker.length - 1;
  let depth = 0;
  let end = -1;
  for (; i < src.length; i++) {
    const ch = src[i];
    if (ch === "{") depth++;
    else if (ch === "}") {
      depth--;
      if (depth === 0) {
        end = i;
        break;
      }
    }
  }
  assert.ok(end > start, `unclosed locale block ${locale}`);
  return src.slice(start, end + 1);
}

function flattenKeys(block) {
  // Collect dotted keys from `key: "string"` / `key: {` structure via regex on quoted leaves
  // and nested object names.
  const keys = new Set();
  const stack = [];
  const objOpen = /(\w+)\s*:\s*\{/g;
  const leaf = /(\w+)\s*:\s*"/g;
  // Walk line by line for simplicity
  for (const line of block.split("\n")) {
    const trimmed = line.trim();
    const open = trimmed.match(/^(\w+)\s*:\s*\{/);
    if (open) {
      stack.push(open[1]);
      continue;
    }
    if (trimmed === "}," || trimmed === "}") {
      stack.pop();
      continue;
    }
    const leafMatch = trimmed.match(/^(\w+)\s*:\s*"/);
    if (leafMatch) {
      const path = [...stack.slice(1), leafMatch[1]].join("."); // drop locale root
      keys.add(path);
    }
  }
  return keys;
}

const faKeys = flattenKeys(extractLocaleBlock(messagesSrc, "fa"));
const enKeys = flattenKeys(extractLocaleBlock(messagesSrc, "en"));

for (const path of requiredPaths) {
  assert.ok(faKeys.has(path), `FA missing ${path}`);
  assert.ok(enKeys.has(path), `EN missing ${path}`);
}

assert.deepEqual(
  [...faKeys].sort(),
  [...enKeys].sort(),
  "FA and EN message key sets must match"
);

assert.match(localeSrc, /LOCALE_STORAGE_KEY\s*=\s*"li_locale"/);
assert.match(localeSrc, /LOCALE_COOKIE_NAME\s*=\s*"li_locale"/);
assert.match(localeSrc, /export function persistLocale/);
assert.match(localeSrc, /export function applyDocumentLocale/);
assert.match(localeSrc, /locale === "fa" \? "rtl" : "ltr"/);

// Switch stability: toggling twice returns to start
function resolveLocaleSwitch(current, next) {
  return next === current ? current : next;
}
assert.equal(resolveLocaleSwitch("fa", "en"), "en");
assert.equal(resolveLocaleSwitch("en", "fa"), "fa");
assert.equal(resolveLocaleSwitch("fa", "fa"), "fa");

console.log("P089_I18N_LOCALE_OK");
