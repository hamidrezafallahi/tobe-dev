/**
 * Smoke for P090 Jalali display helpers (Staff term/invoice dates).
 * Run: node scripts/jalali-date-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const faSrc = readFileSync(join(root, "lib/fa.ts"), "utf8");

// All dashboard dates go through lib/fa.ts: Persian calendar, Persian digits.
assert.match(faSrc, /fa-IR-u-ca-persian/);
assert.match(faSrc, /export function dateFa/);
assert.match(faSrc, /export function dayDateFa/);
assert.match(faSrc, /export function fullDateFa/);
// Date-only values ("2026-08-15") are read as local noon so no time zone can shift the day.
assert.match(faSrc, /\/\^\(\\d\{4\}\)-\(\\d\{2\}\)-\(\\d\{2\}\)\$\//);
assert.match(faSrc, /12, 0, 0\)/);

const DATE_ONLY = /^(\d{4})-(\d{2})-(\d{2})$/;

/** Same rule as parse() in lib/fa.ts. */
function parse(value) {
  if (!value) return null;
  const m = DATE_ONLY.exec(value.trim());
  if (m) return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 12, 0, 0);
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d;
}

function jalaliLatn(value) {
  const date = parse(value);
  if (!date) return value;
  return new Intl.DateTimeFormat("fa-IR-u-ca-persian", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    numberingSystem: "latn",
  }).format(date);
}

function dateFa(value) {
  const date = parse(value);
  if (!date) return "—";
  return new Intl.DateTimeFormat("fa-IR-u-ca-persian-nu-arabext", { day: "numeric", month: "long", year: "numeric" }).format(date);
}

// Known Gregorian → Jalali (ICU)
assert.equal(jalaliLatn("2026-08-15"), "1405/05/24");
assert.equal(jalaliLatn("2026-03-21"), "1405/01/01");
assert.match(dateFa("2026-08-15"), /۱۴۰۵/);
assert.match(dateFa("2026-08-15"), /مرداد/);

// Offset-less backend timestamps are local wall time, so the day never moves.
assert.equal(jalaliLatn("2026-08-15T00:00:00"), "1405/05/24");
assert.equal(jalaliLatn("2026-08-15T23:30:00"), "1405/05/24");

const termsSrc = readFileSync(join(root, "app/dashboard/terms/page.tsx"), "utf8");
const debtorsSrc = readFileSync(join(root, "app/dashboard/debtors/page.tsx"), "utf8");
const formatSrc = readFileSync(join(root, "lib/i18n/format.ts"), "utf8");
// Pages format dates with useI18n().fmtDayDate, which is dayDateFa from lib/fa.ts in Persian.
assert.match(formatSrc, /import \* as faFmt from "@lib\/fa"/);
assert.match(formatSrc, /if \(!en\) return faFmt\.dayDateFa\(value\)/);
assert.match(termsSrc, /fmtDayDate\(term\.startDate\)/);
assert.match(debtorsSrc, /fmtDayDate\(/);

console.log("P090_JALALI_DATE_OK");
