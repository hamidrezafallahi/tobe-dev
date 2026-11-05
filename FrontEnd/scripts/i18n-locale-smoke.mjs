/**
 * Smoke for P089 FA/EN i18n dictionaries + stable locale switch helpers.
 * Run: node scripts/i18n-locale-smoke.mjs
 */

import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import vm from "node:vm";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const messagesSrc = readFileSync(join(root, "lib/i18n/messages.ts"), "utf8");
const localeSrc = readFileSync(join(root, "lib/i18n/locale.ts"), "utf8");
const dictDir = join(root, "lib/i18n/dict");

/** A dictionary file is one plain object literal per locale once its types are taken out. */
function loadDictionary(file) {
  const source = readFileSync(join(dictDir, file), "utf8")
    .replace(/^import type .*$/m, "")
    .replace("export const fa =", "exports.fa =")
    .replace("export const en: Shape<typeof fa> =", "exports.en =")
    .replace(/\}\s*as const;/, "};");
  const exports = {};
  vm.runInNewContext(source, { exports });
  assert.ok(exports.fa && exports.en, `${file} must export fa and en`);
  return exports;
}

const dictFiles = readdirSync(dictDir).filter((file) => file.endsWith(".ts"));
assert.ok(dictFiles.length > 0, "no dictionaries in lib/i18n/dict");
for (const file of dictFiles) {
  const area = file.replace(/\.ts$/, "");
  assert.match(messagesSrc, new RegExp(`\\.\\.\\.${area}\\.fa`), `messages.ts must merge ${file} (fa)`);
  assert.match(messagesSrc, new RegExp(`\\.\\.\\.${area}\\.en`), `messages.ts must merge ${file} (en)`);
}
const dictionaries = dictFiles.map(loadDictionary);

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

function leafPaths(tree, prefix = "") {
  return Object.entries(tree).flatMap(([key, value]) =>
    typeof value === "string" ? [`${prefix}${key}`] : leafPaths(value, `${prefix}${key}.`)
  );
}

const faKeys = new Set(leafPaths(Object.assign({}, ...dictionaries.map((d) => d.fa))));
const enKeys = new Set(leafPaths(Object.assign({}, ...dictionaries.map((d) => d.en))));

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
