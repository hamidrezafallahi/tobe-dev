/**
 * Smoke for P094 accessibility baseline: skip link, focus, labels, contrast.
 * Run: node scripts/a11y-smoke.mjs
 */

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const repo = join(root, "..");

const css = readFileSync(join(root, "app/globals.css"), "utf8");
const skip = readFileSync(join(root, "components/atoms/SkipLink.tsx"), "utf8");
const input = readFileSync(join(root, "components/atoms/Input.tsx"), "utf8");
const button = readFileSync(join(root, "components/atoms/Button.tsx"), "utf8");
const publicLayout = readFileSync(join(root, "components/templates/PublicLayout.tsx"), "utf8");
const dashLayout = readFileSync(join(root, "components/templates/DashboardLayout.tsx"), "utf8");
const nav = readFileSync(join(root, "components/molecules/NavBar.tsx"), "utf8");
const bell = readFileSync(join(root, "components/molecules/NotificationBell.tsx"), "utf8");
const login = readFileSync(join(root, "components/organisms/LoginForm.tsx"), "utf8");
const messages = readFileSync(join(root, "lib/i18n/messages.ts"), "utf8");
const checklist = readFileSync(join(repo, "A11Y.md"), "utf8");

assert.match(css, /:focus-visible/);
assert.match(css, /\.skip-link/);
assert.match(skip, /#main-content/);
assert.match(skip, /a11y\.skip/);
assert.match(publicLayout, /SkipLink/);
assert.match(publicLayout, /id="main-content"/);
assert.match(dashLayout, /SkipLink/);
assert.match(dashLayout, /id="main-content"/);
assert.match(dashLayout, /a11y\.sidebar/);
assert.match(nav, /a11y\.mainNav/);
assert.match(input, /\{label \?/);
assert.match(input, /aria-invalid/);
assert.match(button, /focus-visible:outline/);
assert.match(login, /label=\{t\("auth\.email"\)\}/);
assert.match(login, /label=\{t\("auth\.password"\)\}/);
assert.match(login, /role="alert"/);
assert.match(bell, /aria-expanded/);
assert.match(bell, /Escape/);
assert.match(bell, /a11y\.notifications/);
assert.match(messages, /a11y:\s*\{/);
assert.match(messages, /skip:\s*"Skip to main content"/);
assert.match(messages, /skip:\s*"پرش به محتوای اصلی"/);
assert.match(checklist, /keyboard/i);
assert.match(checklist, /labels/i);
assert.match(checklist, /contrast/i);
assert.match(checklist, /SkipLink/);

function srgbToLin(c) {
  const v = c / 255;
  return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
}

function hexLum(hex) {
  const n = hex.replace("#", "");
  const r = parseInt(n.slice(0, 2), 16);
  const g = parseInt(n.slice(2, 4), 16);
  const b = parseInt(n.slice(4, 6), 16);
  return 0.2126 * srgbToLin(r) + 0.7152 * srgbToLin(g) + 0.0722 * srgbToLin(b);
}

function contrast(a, b) {
  const l1 = hexLum(a);
  const l2 = hexLum(b);
  const [hi, lo] = l1 > l2 ? [l1, l2] : [l2, l1];
  return (hi + 0.05) / (lo + 0.05);
}

const pairs = [
  ["#142033", "#f3f7f8", "ink on surface"],
  ["#5b6b7c", "#f3f7f8", "muted on surface"],
  ["#5b6b7c", "#ffffff", "muted on white"],
  ["#ffffff", "#0f766e", "white on teal"],
  ["#ffffff", "#0f2c4c", "white on navy"],
  ["#ffffff", "#b42318", "white on danger"],
  ["#0b5f59", "#ccfbf1", "teal-dark on teal-soft"],
];

for (const [fg, bg, label] of pairs) {
  const ratio = contrast(fg, bg);
  assert.ok(ratio >= 4.5, `${label} contrast ${ratio.toFixed(2)} < 4.5 (${fg} on ${bg})`);
}

console.log("P094_A11Y_OK");
