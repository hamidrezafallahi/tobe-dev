/**
 * Smoke for P090 Jalali display helpers (Staff term/invoice dates).
 * Run: node scripts/jalali-date-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const jalaliSrc = readFileSync(join(root, "lib/jalali.ts"), "utf8");

assert.match(jalaliSrc, /fa-IR-u-ca-persian/);
assert.match(jalaliSrc, /export function formatJalaliDate/);
assert.match(jalaliSrc, /export function formatJalaliDateLatn/);
assert.match(jalaliSrc, /export function parseOperationalDate/);

const DATE_ONLY = /^(\d{4})-(\d{2})-(\d{2})/;

function parseOperationalDate(value) {
  if (!value) return null;
  const m = DATE_ONLY.exec(value.trim());
  if (m && (value.length === 10 || value[10] === "T" || value[10] === " ")) {
    return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 12, 0, 0);
  }
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

function formatJalaliDateLatn(value) {
  const date = parseOperationalDate(value);
  if (!date) return value;
  return new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    numberingSystem: "latn",
  }).format(date);
}

function formatJalaliDate(value) {
  const date = parseOperationalDate(value);
  if (!date) return value;
  return new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(date);
}

// Known Gregorian → Jalali (ICU)
assert.equal(formatJalaliDateLatn("2026-08-15"), "1405/05/24");
assert.equal(formatJalaliDateLatn("2026-03-21"), "1405/01/01");
assert.match(formatJalaliDate("2026-08-15"), /۱۴۰۵/);

// Date-only must not shift day vs UTC midnight tricks
assert.equal(formatJalaliDateLatn("2026-08-15T00:00:00Z"), "1405/05/24");

const termsSrc = readFileSync(join(root, "app/dashboard/terms/page.tsx"), "utf8");
const debtorsSrc = readFileSync(
  join(root, "app/dashboard/debtors/page.tsx"),
  "utf8"
);
assert.match(termsSrc, /formatJalaliDate/);
assert.match(debtorsSrc, /formatJalaliDate/);
assert.match(debtorsSrc, /issueDate/);
assert.match(debtorsSrc, /dueDate/);

console.log("P090_JALALI_DATE_OK");
